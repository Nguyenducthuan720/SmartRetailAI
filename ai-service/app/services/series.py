"""Daily sales series feeding the forecasting experiment.

The output contract mirrors retail.daily_sales_aggregations so one model code
serves both the M5 experiment and the live PostgreSQL feed. Two sources exist:

* M5 files the researcher places in datasets/m5. Redistribution of those files
  requires a Kaggle sign-in, so nothing here downloads them automatically.
* A seeded synthetic generator used when the files are absent. It reproduces the
  same shapes (weekly cycle, promotions, intermittent demand, partial first day)
  so the pipeline, the tests and the demo run on any machine.

Every series is a contiguous daily grid. A day without a shipped order carries
total_sold_qty 0, and stockout_hours stays NULL wherever availability was not
observed for the whole day, which is always the case for M5.
"""

from __future__ import annotations

import json
import uuid
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from pathlib import Path
from zoneinfo import ZoneInfo

import numpy as np
import pandas as pd

from app.core.config import settings

M5_DAY_COLUMNS = [f"d_{n}" for n in range(1, 1942)]
M5_VALIDATION_DAYS = 1913
M5_FIRST_DATE = pd.Timestamp("2011-01-29")
M5_STORES = ("CA_1", "TX_1")
M5_ITEMS_PER_GROUP = 25
M5_MIRROR_SCALE = 0.6

SYNTH_TENANTS = ("DN-THU-HAI", "DN-THU-BON")
SYNTH_BRANCHES = ("CN-HOAN KIEM", "CN-Q7", "CN-DONG DA")
SYNTH_SKUS = 25
SYNTH_DAYS = 730

FRAME_COLUMNS = [
    "tenant_id", "tenant_key", "branch_id", "branch_key",
    "product_id", "sku", "product_name", "record_date",
    "total_sold_qty", "avg_selling_price", "is_promo_day", "stockout_hours",
]

_ID_NAMESPACE = uuid.uuid5(uuid.NAMESPACE_DNS, "smartretailai.local")


def stable_id(kind: str, key: str) -> str:
    """Deterministic UUID so reruns address the same series."""
    return str(uuid.uuid5(_ID_NAMESPACE, f"{kind}:{key}"))


@dataclass(frozen=True)
class SeriesBundle:
    frame: pd.DataFrame
    manifest: dict = field(default_factory=dict)
    calendar_events: dict[pd.Timestamp, bool] = field(default_factory=dict)

    @property
    def as_of(self) -> pd.Timestamp:
        return self.frame["record_date"].max()

    def groups(self) -> pd.DataFrame:
        keys = ["tenant_id", "tenant_key", "branch_id", "branch_key", "product_id", "sku"]
        return (self.frame.groupby(keys, as_index=False)["total_sold_qty"]
                .agg(days="size", units="sum"))


def load_series(*, force_source: str | None = None) -> SeriesBundle:
    """auto prefers the M5 files and falls back to the seeded generator.

    A named source is strict: asking for m5 without the files raises, so an
    experiment row can never claim the real dataset while reading synthetic
    numbers. The manifest records which branch actually produced the frame.
    """
    if force_source == "synthetic":
        return _synthetic()
    if force_source == "m5" or _m5_files_ready(settings.m5_dir):
        if not _m5_files_ready(settings.m5_dir):
            raise FileNotFoundError(
                f"Thiếu calendar.csv hoặc sales_train_evaluation.csv trong {settings.m5_dir}.")
        return _from_m5(settings.m5_dir)
    return _synthetic()


def _m5_files_ready(directory: Path) -> bool:
    return all((directory / name).is_file() for name in
               ("calendar.csv", "sales_train_evaluation.csv"))


def _from_m5(directory: Path) -> SeriesBundle:
    calendar = pd.read_csv(directory / "calendar.csv", parse_dates=["date"])
    if {"event_name_1", "event_name_2"}.issubset(calendar.columns):
        calendar["is_promo_day"] = calendar[["event_name_1", "event_name_2"]].notna().any(axis=1)
    else:
        # Older prepared calendars used a single event column.
        calendar["is_promo_day"] = ~calendar["event_wm_yr_d"].fillna("").isin(["", "WM_HISTORIC"])
    promo = calendar.rename(columns={"date": "record_date"})[["record_date", "is_promo_day"]]

    sales_file = directory / "sales_train_evaluation.csv"
    means = _m5_item_means(sales_file)
    selection = {store: _select_items(means.loc[store]) for store in M5_STORES}

    long = _m5_long(sales_file, selection)
    long["record_date"] = M5_FIRST_DATE + pd.to_timedelta(long["day_index"] - 1, unit="D")
    long = long.merge(promo, on="record_date", how="left")
    long["is_promo_day"] = long["is_promo_day"].fillna(False).astype(bool)

    frames = []
    for store in M5_STORES:
        branch_key = f"M5-{store}"
        part = long[long["store_id"] == store].copy()
        part["tenant_key"] = SYNTH_TENANTS[0]
        part["branch_key"] = branch_key
        frames.append(_shape_m5(part))

        # Second tenant reuses the same SKU codes at a different scale so tenant
        # isolation is exercised on identical item identifiers.
        mirror = part.copy()
        mirror["tenant_key"] = SYNTH_TENANTS[1]
        mirror["total_sold_qty"] = np.rint(mirror["total_sold_qty"] * M5_MIRROR_SCALE).astype("int64")
        frames.append(_shape_m5(mirror))

    frame = pd.concat(frames, ignore_index=True)
    manifest = {
        "source": "m5",
        "dataset_dir": str(directory),
        "stores": list(M5_STORES),
        "items_per_group": M5_ITEMS_PER_GROUP,
        "selection": {store: sorted(items) for store, items in selection.items()},
        "mirror_scale": M5_MIRROR_SCALE,
        "price_column": "not loaded",
        "is_promo_day": "Calendar event indicator used as a proxy. Actual promotions are unknown in M5.",
        "stockout_hours": "NULL for every day: M5 records sold units only, with no stock history",
        "caveat": "Observed units stand in for demand; stockout days therefore understate true demand.",
    }
    return SeriesBundle(_finalize(frame), manifest, dict(zip(promo["record_date"], promo["is_promo_day"])))


def _m5_item_means(sales_file: Path) -> pd.DataFrame:
    """Mean daily units over the validation window, read in chunks so the
    450 MB wide file never lands in memory whole."""
    columns = ["item_id", "store_id", "dept_id", "cat_id"] + M5_DAY_COLUMNS[:M5_VALIDATION_DAYS]
    sums: dict[tuple[str, str], float] = {}
    for chunk in pd.read_csv(sales_file, usecols=columns, chunksize=2000):
        values = chunk[M5_DAY_COLUMNS[:M5_VALIDATION_DAYS]].to_numpy(dtype="float64").sum(axis=1)
        for key, total in zip(zip(chunk["store_id"], chunk["item_id"]), values):
            sums[key] = sums.get(key, 0.0) + total
    frame = pd.DataFrame([(store, item, total / M5_VALIDATION_DAYS)
                          for (store, item), total in sums.items()],
                         columns=["store_id", "item_id", "mean_units"])
    return frame.pivot(index="store_id", columns="item_id", values="mean_units")


def _select_items(means: pd.Series) -> list[str]:
    """25 steady sellers and 25 slow movers, chosen on the training window only."""
    ordered = means.dropna().sort_values(ascending=False)
    steady = list(ordered.index[:M5_ITEMS_PER_GROUP])
    active = ordered[ordered > 0]
    slow = list(active.index[-M5_ITEMS_PER_GROUP:])
    return sorted(dict.fromkeys(steady + slow))


def _m5_long(sales_file: Path, selection: dict[str, list[str]]) -> pd.DataFrame:
    selected = pd.DataFrame([(store, item) for store, items in selection.items() for item in items],
                            columns=["store_id", "item_id"])
    rows = []
    for chunk in pd.read_csv(sales_file, chunksize=2000):
        part = chunk.merge(selected, on=["store_id", "item_id"], how="inner", validate="many_to_one")
        if part.empty:
            continue
        rows.append(part.melt(id_vars=["item_id", "store_id"], value_vars=M5_DAY_COLUMNS,
                              var_name="day", value_name="total_sold_qty"))
    if not rows:
        raise RuntimeError("Không tìm thấy dòng M5 nào cho các cửa hàng đã chọn.")
    long = pd.concat(rows, ignore_index=True)
    long["day_index"] = long["day"].str.slice(2).astype("int64")
    long["total_sold_qty"] = long["total_sold_qty"].astype("int64")
    return long[["store_id", "item_id", "day_index", "total_sold_qty"]]


def _shape_m5(part: pd.DataFrame) -> pd.DataFrame:
    out = pd.DataFrame({
        "tenant_key": part["tenant_key"],
        "branch_key": part["branch_key"],
        "sku": part["item_id"],
        "product_name": part["item_id"],
        "record_date": part["record_date"],
        "total_sold_qty": part["total_sold_qty"],
        "is_promo_day": part["is_promo_day"],
    })
    out["avg_selling_price"] = pd.NA
    out["stockout_hours"] = pd.NA
    return out


_WEEKLY_SHAPE = np.array([0.85, 0.80, 0.85, 0.95, 1.25, 1.55, 1.10])


def _synthetic() -> SeriesBundle:
    rng = np.random.default_rng(settings.seed)
    today = datetime.now(ZoneInfo(settings.business_timezone)).date()
    end = pd.Timestamp(today - timedelta(days=1))
    dates = pd.date_range(end=end, periods=SYNTH_DAYS, freq="D")
    weekday = dates.dayofweek.to_numpy()

    frames = []
    layout = [(SYNTH_TENANTS[0], branch) for branch in SYNTH_BRANCHES[:2]]
    layout += [(SYNTH_TENANTS[1], SYNTH_BRANCHES[0])]
    for tenant_key, branch_key in layout:
        branch_scale = 0.6 if tenant_key == SYNTH_TENANTS[1] else float(rng.uniform(0.8, 1.2))
        for index in range(SYNTH_SKUS):
            sku = f"{'CF' if index % 3 == 0 else 'TR' if index % 3 == 1 else 'HD'}{index + 1:02d}"
            slow = index >= SYNTH_SKUS - 8
            base = rng.uniform(0.35, 1.1) if slow else rng.uniform(3.0, 9.0)
            frames.append(_synth_series(
                rng, dates, weekday, tenant_key, branch_key, sku, base,
                trend=rng.uniform(-0.0006, 0.0012) * branch_scale,
                scale=branch_scale, price=rng.choice([39000, 45000, 59000, 89000, 129000]),
            ))
    frame = pd.concat(frames, ignore_index=True)
    manifest = {
        "source": "synthetic",
        "seed": settings.seed,
        "days": SYNTH_DAYS,
        "series_end": end.date().isoformat(),
        "tenants": list(dict.fromkeys(t for t, _ in layout)),
        "branches": sorted(dict.fromkeys(b for _, b in layout)),
        "skus_per_series": SYNTH_SKUS,
        "slow_movers_per_series": 8,
        "stockout_hours": "simulated; NULL on each series' first day because tracking starts mid-day",
        "caveat": "Pin AI__SeriesEnd and AI__Seed for bit-identical reruns of the thesis tables.",
    }
    return SeriesBundle(_finalize(frame), manifest)


def _synth_series(rng, dates, weekday, tenant_key, branch_key, sku,
                  base, trend, scale, price) -> pd.DataFrame:
    n = len(dates)
    level = base * scale * _WEEKLY_SHAPE[weekday] * (1.0 + trend * np.arange(n))
    promo_mask = np.zeros(n, dtype=bool)
    for _ in range(rng.integers(4, 9)):
        start = int(rng.integers(0, n - 4))
        length = int(rng.integers(2, 5))
        level[start:start + length] *= rng.uniform(1.4, 2.4)
        promo_mask[start:start + length] = True

    demand = rng.poisson(np.clip(level, 0, None))
    # Censored days: stock ran out part-way through, so observed units < demand.
    outage_hours = np.zeros(n)
    for i in np.flatnonzero(rng.random(n) < 0.03):
        outage_hours[i] = float(rng.uniform(2, 10))
        demand[i] = rng.binomial(int(demand[i]), max(0.0, 1 - outage_hours[i] / 24))

    price_column = np.where(promo_mask, np.rint(price * 0.85), price).astype(float)
    stockout = np.where(outage_hours > 0, outage_hours, 0.0)
    stockout[0] = np.nan  # tracking began mid-day, so the first day is partial
    return pd.DataFrame({
        "tenant_key": tenant_key, "branch_key": branch_key, "sku": sku,
        "product_name": f"Mẫu {sku} {branch_key}", "record_date": dates,
        "total_sold_qty": demand.astype("int64"),
        "avg_selling_price": price_column,
        "is_promo_day": promo_mask,
        "stockout_hours": stockout,
    })


def _finalize(frame: pd.DataFrame) -> pd.DataFrame:
    out = frame.copy()
    for kind, keys in (("tenant", out["tenant_key"]),
                       ("branch", out["tenant_key"] + "/" + out["branch_key"]),
                       ("product", out["tenant_key"] + "/" + out["sku"])):
        out[kind + "_id"] = keys.map({key: stable_id(kind, key) for key in keys.unique()})
    out["record_date"] = pd.to_datetime(out["record_date"]).dt.normalize()
    out["total_sold_qty"] = out["total_sold_qty"].astype("int64")
    out["avg_selling_price"] = pd.array(out["avg_selling_price"], dtype="Float64")
    out["stockout_hours"] = pd.array(out["stockout_hours"], dtype="Float64")
    out["is_promo_day"] = out["is_promo_day"].astype(bool)
    out = out.sort_values(["tenant_key", "branch_key", "sku", "record_date"]).reset_index(drop=True)
    return out[FRAME_COLUMNS]


def write_manifest(bundle: SeriesBundle, path: Path) -> Path:
    path.parent.mkdir(parents=True, exist_ok=True)
    payload = dict(bundle.manifest)
    payload.update({
        "rows": int(len(bundle.frame)),
        "series": int(bundle.frame.groupby(["tenant_id", "branch_id", "product_id"]).ngroups),
        "first_date": bundle.frame["record_date"].min().date().isoformat(),
        "last_date": bundle.frame["record_date"].max().date().isoformat(),
        "horizon_days": settings.horizon_days,
        "generated_at": datetime.now(ZoneInfo(settings.business_timezone)).isoformat(),
    })
    path.write_text(json.dumps(payload, indent=2, ensure_ascii=False), encoding="utf-8")
    return path

