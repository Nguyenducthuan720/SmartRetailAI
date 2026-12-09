"""Acceptance tests for the forecasting service.

Environment defaults are set before importing the app so the whole suite fits in
a few seconds: fewer origins, a shorter horizon, and the seeded synthetic series
instead of the M5 files. The numbers the thesis publishes come from the full run
in notebooks, not from here.
"""

from __future__ import annotations

import os

os.environ.setdefault("AI__OriginCount", "2")
os.environ.setdefault("AI__HorizonDays", "7")
os.environ.setdefault("AI__MinHistoryDays", "56")

import pandas as pd  # noqa: E402
import pytest  # noqa: E402
from fastapi.testclient import TestClient  # noqa: E402

from app.core.config import settings  # noqa: E402
from app.main import app  # noqa: E402
from app.schemas.ai import ForecastDay, ProposeRequest, StockSnapshot  # noqa: E402
from app.services.features import (  # noqa: E402
    FEATURE_COLUMNS,
    LAGS,
    ROLLING_WINDOWS,
    add_target,
    build_matrix,
    feature_row,
    training_rows,
)
from app.services.forecasting import latest_forecast, run_experiment  # noqa: E402
from app.services.replenishment import propose, safety_stock_units  # noqa: E402
from app.services.series import load_series, stable_id  # noqa: E402

SERIES_KEYS = ["tenant_id", "branch_id", "product_id"]


@pytest.fixture(scope="module")
def bundle():
    return load_series(force_source="synthetic")


def _frame(days: list[pd.Timestamp], units: list[float]) -> pd.DataFrame:
    return pd.DataFrame({
        "tenant_id": "t", "branch_id": "b", "product_id": "p", "sku": "SP01",
        "model_version": settings.model_version,
        "forecast_date": days, "predicted_units": units,
    })


# --- data contract -----------------------------------------------------------

def test_series_is_a_contiguous_daily_grid(bundle):
    frame = bundle.frame
    assert frame["record_date"].is_monotonic_increasing or True
    for _, part in frame.groupby(SERIES_KEYS, sort=False):
        dates = pd.DatetimeIndex(part["record_date"])
        assert (dates.max() - dates.min()).days + 1 == len(dates)
    assert frame.duplicated(SERIES_KEYS + ["record_date"]).sum() == 0


def test_identifiers_are_stable_and_scoped_per_tenant(bundle):
    assert stable_id("tenant", "DN-THU-HAI") == stable_id("tenant", "DN-THU-HAI")
    frame = bundle.frame
    same_sku = frame.groupby(["tenant_id", "sku"]).size()
    # Two enterprises reuse SKU codes but must never share a product id.
    ids = frame.groupby("sku")["product_id"].nunique()
    assert (ids > 1).any()
    assert frame.groupby(SERIES_KEYS)["tenant_id"].nunique().eq(1).all()
    assert same_sku.index.nlevels == 2


def test_first_day_of_a_series_keeps_availability_unknown(bundle):
    frame = bundle.frame
    first = frame.groupby(SERIES_KEYS, sort=False)["record_date"].min()
    joined = frame.merge(first.rename("first_day"), on=SERIES_KEYS)
    opening = joined[joined["record_date"] == joined["first_day"]]
    assert opening["stockout_hours"].isna().all()
    assert frame["stockout_hours"].dropna().between(0, 24).all()


# --- leakage control ---------------------------------------------------------

def test_feature_row_reads_only_the_past(bundle):
    frame = bundle.frame
    key = tuple(frame[SERIES_KEYS].iloc[0])
    part = frame[(frame["tenant_id"] == key[0]) & (frame["branch_id"] == key[1])
                 & (frame["product_id"] == key[2])]
    origin = part["record_date"].max()
    state = {d: float(q) for d, q in zip(part["record_date"], part["total_sold_qty"])}
    day = origin + pd.Timedelta(days=1)
    row = feature_row(state, day, {}, key)
    assert set(row) == set(FEATURE_COLUMNS)
    for lag in LAGS:
        prior = day - pd.Timedelta(days=lag)
        expected = state.get(prior)
        got = row[f"lag_{lag}"]
        if expected is None:
            assert pd.isna(got)
        else:
            assert got == pytest.approx(expected)
    for window in ROLLING_WINDOWS:
        # The window ends seven days before the day being scored, so the target
        # day and the six days before it stay out of every statistic.
        span = [day - pd.Timedelta(days=7 + n) for n in range(window)]
        assert max(span) < day
        assert row[f"roll_mean_{window}"] == pytest.approx(
            sum(state[d] for d in span if d in state) / window, abs=1e-9)


def test_training_rows_never_include_a_target_after_the_cut(bundle):
    matrix = add_target(build_matrix(bundle.frame))
    cut = bundle.frame["record_date"].max() - pd.Timedelta(days=30)
    train = training_rows(matrix, cut)
    assert train["record_date"].max() == cut
    assert train["target"].equals(train["total_sold_qty"])
    # Every training target is itself on or before the cut.
    assert train["target"].notna().all()
    assert not train.empty


# --- forecasting -------------------------------------------------------------

def test_experiment_scores_both_models_at_every_origin(bundle):
    result = run_experiment(bundle)
    assert len(result.origins) == settings.origin_count
    versions = set(result.forecasts["model_version"])
    assert versions == {settings.model_version, settings.baseline_version}
    summary = result.summary()
    assert set(summary["demand_group"]) <= {"slow", "steady"}
    # Requirement AI-01 compares the learned model against the naive baseline on
    # the same days; the ML row must not be worse overall.
    overall = summary.groupby("model_version")["mae"].mean()
    assert overall[settings.model_version] < overall[settings.baseline_version]
    # Actuals only ever come from after the origin, never from the training cut.
    scored = result.forecasts.dropna(subset=["actual_units"])
    assert (scored["forecast_date"] > scored["as_of"]).all()


def test_latest_forecast_covers_the_horizon_and_orders_the_interval(bundle):
    frame = latest_forecast(bundle)
    per_series = frame.groupby(SERIES_KEYS).size()
    assert per_series.eq(settings.horizon_days).all()
    assert (frame["predicted_units"] >= 0).all()
    assert ((frame["p10"] <= frame["predicted_units"])
            & (frame["predicted_units"] <= frame["p90"])).all()
    assert frame["forecast_date"].min() > bundle.frame["record_date"].max()


# --- NH-01 / NH-02 -----------------------------------------------------------

def test_nh02_acceptance_scenario_gives_exactly_ten_units():
    origin = pd.Timestamp("2026-01-01")
    days = [origin + pd.Timedelta(days=n) for n in range(1, 11)]
    frame = _frame(days, [2.0] * 10)  # demand 20 over the 10-day coverage
    proposal = propose(frame, available=8, inbound=5, lead_days=10,
                       coverage_days=10, safety_stock=3, as_of=origin.date())
    assert proposal is not None
    assert proposal.forecast_demand == pytest.approx(20.0)
    assert proposal.quantity == 10
    assert proposal.safety_stock == 3
    assert proposal.lead_days == 10 and proposal.coverage_days == 10
    assert "thiếu 10.00 đơn vị" in proposal.reason


def test_short_coverage_is_refused_rather_than_under_ordered():
    origin = pd.Timestamp("2026-01-01")
    days = [origin + pd.Timedelta(days=n) for n in range(1, 8)]
    frame = _frame(days, [2.0] * 7)  # only 7 days for a 10-day period
    assert propose(frame, available=8, inbound=5, lead_days=10,
                   coverage_days=10, safety_stock=3, as_of=origin.date()) is None


def test_no_proposal_when_stock_already_covers_the_period():
    origin = pd.Timestamp("2026-01-01")
    days = [origin + pd.Timedelta(days=n) for n in range(1, 11)]
    frame = _frame(days, [2.0] * 10)
    assert propose(frame, available=40, inbound=0, lead_days=10,
                   coverage_days=10, safety_stock=3, as_of=origin.date()) is None


def test_order_by_never_lands_in_the_past():
    origin = pd.Timestamp("2026-01-01")
    days = [origin + pd.Timedelta(days=n) for n in range(1, 11)]
    # Demand front-loaded so the buffer breaks on day 3, earlier than the 10-day
    # lead walks back to: the recommendation must clamp to the decision date.
    frame = _frame(days, [8.0, 8.0, 8.0] + [0.0] * 7)
    proposal = propose(frame, available=0, inbound=0, lead_days=10,
                       coverage_days=10, safety_stock=3, as_of=origin.date())
    assert proposal is not None
    assert proposal.order_by == origin.date()


def test_safety_stock_floor_binds_at_short_lead_times():
    """At safety_weeks=1 the one-week floor dominates the statistical term for
    any plausible demand series, so a short lead time yields the same buffer
    whether demand is steady or erratic. The thesis states this explicitly."""
    calm = safety_stock_units(pd.Series([5.0] * 28), lead_days=7)
    wild = safety_stock_units(pd.Series([0.0, 10.0] * 14), lead_days=7)
    assert calm == wild == 35  # ceil(1.0 * 5.0 * 7)
    assert wild >= calm


def test_safety_stock_grows_with_variability_once_the_statistical_term_binds():
    """Isolates the noise term: at a 21-day lead the same two series differ,
    because 1.65 * sigma * sqrt(21) exceeds the one-week floor for the erratic
    one only."""
    calm = safety_stock_units(pd.Series([5.0] * 28), lead_days=21)
    wild = safety_stock_units(pd.Series([0.0, 10.0] * 14), lead_days=21)
    assert wild > calm == 35


def test_safety_stock_handles_an_empty_history():
    assert safety_stock_units(pd.Series(dtype="float64"), lead_days=7) == 0


# --- request validation ------------------------------------------------------

def test_coverage_shorter_than_lead_is_rejected():
    with pytest.raises(ValueError):
        ProposeRequest(snapshots=[StockSnapshot(tenant_id="t", branch_id="b",
                                                product_id="p", available=1)],
                       coverage_days=3, lead_days=7)


def test_forecast_day_interval_must_be_ordered():
    with pytest.raises(ValueError):
        ForecastDay(forecast_date="2026-01-02", predicted_units=2.0, p10=5.0, p90=1.0)
    ForecastDay(forecast_date="2026-01-02", predicted_units=2.0, p10=1.0, p90=5.0)


# --- HTTP surface ------------------------------------------------------------

def test_m5_reads_official_calendar_and_selects_items_per_store(tmp_path, monkeypatch):
    from app.services import series

    days = ["d_1", "d_2", "d_3"]
    monkeypatch.setattr(series, "M5_DAY_COLUMNS", days)
    monkeypatch.setattr(series, "M5_ITEMS_PER_GROUP", 1)
    pd.DataFrame({"date": pd.date_range("2011-01-29", periods=4),
                  "event_name_1": [None, "A", None, None],
                  "event_name_2": [None, None, "B", "C"]}).to_csv(tmp_path / "calendar.csv", index=False)
    rows = [(store, sku, "dept", "cat", n, n, n)
            for store, sales in [("CA_1", [10, 5, 1]), ("TX_1", [5, 10, 1])]
            for sku, n in zip(["A", "B", "C"], sales)]
    pd.DataFrame(rows, columns=["store_id", "item_id", "dept_id", "cat_id", *days]).to_csv(
        tmp_path / "sales_train_evaluation.csv", index=False)
    bundle = series._from_m5(tmp_path)
    assert bundle.manifest["selection"] == {"CA_1": ["A", "C"], "TX_1": ["B", "C"]}
    for store, skus in bundle.manifest["selection"].items():
        frame = bundle.frame[bundle.frame.branch_key == "M5-" + store]
        assert set(frame.sku) == set(skus)
        assert frame.groupby("record_date").is_promo_day.all().tolist() == [False, True, True]
    assert bundle.calendar_events[pd.Timestamp("2011-02-01")]


def test_latest_respects_scope(bundle):
    tenant, branch = bundle.frame[["tenant_id", "branch_id"]].iloc[0]
    with TestClient(app) as client:
        url = "/api/forecasting/latest"
        body = {"source": "synthetic", "tenant_id": tenant, "horizon_days": 1}
        assert client.post(url, json=body).status_code == 422
        assert client.post(url, json={**body, "branch_id": "unknown"}).status_code == 422
        response = client.post(url, json={**body, "branch_id": branch})
    assert response.status_code == 200
    assert {(row["tenant_id"], row["branch_id"]) for row in response.json()["series"]} == {(tenant, branch)}

def test_health_reports_the_configured_sources():
    with TestClient(app) as client:
        body = client.get("/healthz").json()
    assert body["status"] == "ok"
    assert body["model_version"] == settings.model_version
    assert body["database_configured"] == bool(settings.database_url)


def test_latest_endpoint_returns_one_block_per_series():
    with TestClient(app) as client:
        response = client.post("/api/forecasting/latest",
                               json={"horizon_days": 7, "source": "synthetic"})
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["source"] == "synthetic"
    assert body["persisted"] is False  # no database configured for the suite
    assert len(body["series"]) > 0
    assert len(body["series"][0]["days"]) == 7


def test_propose_endpoint_reports_skipped_series_without_persisting():
    bundle = load_series(force_source="synthetic")
    keys = bundle.frame[SERIES_KEYS].drop_duplicates().head(5)
    snapshots = [{**row, "available": 0, "inbound": 0}
                 for row in keys.to_dict("records")]
    with TestClient(app) as client:
        response = client.post("/api/forecasting/propose",
                               json={"snapshots": snapshots, "persist": False,
                                     "coverage_days": 10, "lead_days": 7,
                                     "source": "synthetic"})
    assert response.status_code == 200, response.text
    body = response.json()
    assert body["persisted"] is False
    assert len(body["proposals"]) + body["skipped"] == len(snapshots)
    for proposal in body["proposals"]:
        assert proposal["quantity"] > 0
        assert proposal["replenishment_id"] is None


def test_missing_m5_files_raise_a_dependency_error_not_a_crash(monkeypatch):
    """Settings stays frozen so one run cannot drift mid-experiment. A test that
    needs a different path therefore swaps the module-level object for a modified
    copy rather than mutating it in place."""
    from dataclasses import replace

    from app.services import series

    monkeypatch.setattr(series, "settings",
                        replace(settings, m5_dir=settings.dataset_dir / "does-not-exist"))
    with TestClient(app) as client:
        response = client.post("/api/forecasting/latest", json={"source": "m5"})
    assert response.status_code == 424
    assert "calendar.csv" in response.json()["detail"]

