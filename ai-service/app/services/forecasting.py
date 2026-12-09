"""Rolling-origin forecast and evaluation for requirement AI-01.

At each origin both predictors produce the next ``horizon_days`` values. ML
prediction is recursive: a day's output joins the state before the next day is
scored, so the same code covers a seven-day horizon and the longer coverage a
replenishment decision needs.

Leakage control follows the thesis plan. The pooled model is fitted once on rows
whose target still falls before the earliest origin, then applied to every
origin. Demand groups are labelled on the same training window. No value dated
after an origin reaches that origin's forecast.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import timedelta

import numpy as np
import pandas as pd

from app.core.config import settings
from app.services.features import (
    SERIES_KEYS,
    add_target,
    baseline_prediction,
    build_matrix,
    fit_models,
    predict_one_day,
    training_rows,
)
from app.services.series import SeriesBundle

FORECAST_COLUMNS = SERIES_KEYS + ["sku", "as_of", "model_version", "forecast_date",
                                   "predicted_units", "p10", "p90", "actual_units", "demand_group"]


@dataclass
class ExperimentResult:
    forecasts: pd.DataFrame
    metrics: pd.DataFrame
    origins: list[pd.Timestamp]
    horizon_days: int
    manifest: dict = field(default_factory=dict)

    def summary(self) -> pd.DataFrame:
        """MAE and bias per model and demand group, pooled over origins."""
        scored = self.forecasts.dropna(subset=["absolute_error"])
        return (scored.groupby(["model_version", "demand_group"], as_index=False)
                .agg(origins=("as_of", "nunique"), days=("forecast_date", "count"),
                     mae=("absolute_error", "mean"), bias=("signed_error", "mean"))
                .sort_values(["demand_group", "model_version"]).reset_index(drop=True))


def run_experiment(bundle: SeriesBundle, *, horizon_days: int = settings.horizon_days,
                   origins: int = settings.origin_count) -> ExperimentResult:
    series = bundle.frame
    last = series["record_date"].max()
    # Origins walk backwards from the newest date, so the earliest one is also
    # the training cut: everything after it belongs to the evaluation period.
    first_day = series["record_date"].min()
    origin_dates = sorted(
        d for d in (last - timedelta(days=horizon_days * (n + 1)) for n in range(origins))
        if d >= first_day + timedelta(days=35)
    )
    if not origin_dates:
        raise RuntimeError("Lịch sử ngắn hơn số mốc dự báo yêu cầu; giảm AI__OriginCount.")

    train_end = origin_dates[0]
    labels = _demand_groups(series, train_end)
    matrix = add_target(build_matrix(series))
    median, quantiles = fit_models(training_rows(matrix, train_end))
    promo = _promo_lookup(series)
    skus = _sku_lookup(series)
    history = _history_by_series(series)

    rows = []
    for origin in origin_dates:
        cutoff = origin + timedelta(days=1)
        for key, observed in history.items():
            known = {d: q for d, q in observed.items() if d < cutoff}
            future = pd.date_range(origin + timedelta(days=1), periods=horizon_days, freq="D")
            point, low, high = [], [], []
            working = dict(known)
            for day in future:
                p, p10, p90 = predict_one_day(median, quantiles, working, day, promo, key)
                point.append(p)
                low.append(p10)
                high.append(p90)
                working[day] = p  # recursive input for the following days
            base = baseline_prediction(_history_frame(known), future)
            for i, day in enumerate(future):
                actual = observed.get(day)
                rows.append((*key, skus[key], origin, settings.model_version, day,
                             point[i], low[i], high[i], actual, labels.get(key, "steady")))
                rows.append((*key, skus[key], origin, settings.baseline_version, day,
                             float(base[i]), np.nan, np.nan, actual, labels.get(key, "steady")))

    forecasts = pd.DataFrame(rows, columns=FORECAST_COLUMNS)
    forecasts["absolute_error"] = (forecasts["predicted_units"] - forecasts["actual_units"]).abs()
    forecasts["signed_error"] = forecasts["predicted_units"] - forecasts["actual_units"]
    metrics = (forecasts.dropna(subset=["absolute_error"])
               .groupby(["as_of", "model_version", "demand_group"], as_index=False)
               .agg(days=("forecast_date", "count"), mae=("absolute_error", "mean"),
                    bias=("signed_error", "mean")))
    manifest = {
        "horizon_days": horizon_days,
        "origins": [d.date().isoformat() for d in origin_dates],
        "train_end_inclusive": train_end.date().isoformat(),
        "slow_threshold_units_per_day": settings.slow_moving_threshold,
        "model_version": settings.model_version,
        "baseline_version": settings.baseline_version,
        "quantiles": [settings.quantile_low, settings.quantile_high],
        "series_scored": int(forecasts.groupby(SERIES_KEYS).ngroups),
    }
    return ExperimentResult(forecasts, metrics, origin_dates, horizon_days, manifest)


def latest_forecast(bundle: SeriesBundle, *, horizon_days: int = settings.horizon_days) -> pd.DataFrame:
    """One forward run at the newest date, the shape the service exposes to the API."""
    series = bundle.frame
    origin = series["record_date"].max()
    matrix = add_target(build_matrix(series))
    median, quantiles = fit_models(training_rows(matrix, origin))
    promo = _promo_lookup(series)
    skus = _sku_lookup(series)
    history = _history_by_series(series)

    rows = []
    for key, observed in history.items():
        working = dict(observed)
        for n in range(1, horizon_days + 1):
            day = origin + timedelta(days=n)
            if day in bundle.calendar_events:
                promo[(*key, day)] = bundle.calendar_events[day]
            point, p10, p90 = predict_one_day(median, quantiles, working, day, promo, key)
            rows.append((*key, skus[key], origin, settings.model_version, day, point, p10, p90))
            working[day] = point
    return pd.DataFrame(rows, columns=SERIES_KEYS + ["sku", "as_of", "model_version",
                                                      "forecast_date", "predicted_units", "p10", "p90"])


def _history_by_series(series: pd.DataFrame) -> dict:
    """Observed units per (tenant, branch, product), keyed by date."""
    out: dict[tuple, dict] = {}
    for key, group in series.groupby(SERIES_KEYS, sort=False):
        out[key] = {d: float(q) for d, q in zip(group["record_date"], group["total_sold_qty"])}
    return out


def _promo_lookup(series: pd.DataFrame) -> dict:
    columns = SERIES_KEYS + ["record_date", "is_promo_day"]
    return {(t, b, p, d): bool(v) for t, b, p, d, v in
            series[columns].itertuples(index=False, name=None)}


def _sku_lookup(series: pd.DataFrame) -> dict:
    columns = SERIES_KEYS + ["sku"]
    return {(t, b, p): s for t, b, p, s in
            series[columns].drop_duplicates().itertuples(index=False, name=None)}


def _history_frame(observed: dict) -> pd.DataFrame:
    dates = pd.DatetimeIndex(sorted(observed))
    return pd.DataFrame({"record_date": dates,
                         "total_sold_qty": [observed[d] for d in dates]})


def _demand_groups(series: pd.DataFrame, train_end: pd.Timestamp) -> dict:
    """Label on the training window only, so the slow-mover subset never sees
    the evaluation period it is later measured on."""
    train = series[series["record_date"] < train_end]
    means = train.groupby(SERIES_KEYS)["total_sold_qty"].mean()
    return {key: ("slow" if value < settings.slow_moving_threshold else "steady")
            for key, value in means.items()}

