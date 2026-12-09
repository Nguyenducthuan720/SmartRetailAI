"""Lag features and the two predictors compared in the thesis.

Requirement AI-01 says only information available at the forecast origin may
influence a prediction. Two rules enforce that here:

* ``training_rows`` keeps only rows whose target (sales on the feature date) is
  on or before the training cut, so a fitted model never sees a later day.
* ``feature_row`` builds a design row from a state dictionary holding observed
  values up to the origin, and nothing else.

The baseline copies the same weekday one week back. The ML model uses lags,
rolling statistics and calendar/promotion flags, pooled across all series so
slow movers borrow strength from steady ones.
"""

from __future__ import annotations

import numpy as np
import pandas as pd

from app.core.config import settings

SERIES_KEYS = ["tenant_id", "branch_id", "product_id"]
LAGS = (7, 14, 21, 28)
ROLLING_WINDOWS = (7, 14, 28)

FEATURE_COLUMNS = [
    "day_of_week", "month", "quarter", "is_promo_day",
    *[f"lag_{n}" for n in LAGS],
    *[f"roll_mean_{n}" for n in ROLLING_WINDOWS],
    *[f"roll_std_{n}" for n in ROLLING_WINDOWS],
]


def build_matrix(series: pd.DataFrame) -> pd.DataFrame:
    """Expand a daily grid into feature rows, one contiguous block per series."""
    frames = []
    for _, part in series.sort_values(SERIES_KEYS + ["record_date"]).groupby(SERIES_KEYS, sort=False):
        p = part.copy()
        quantity = p["total_sold_qty"].astype("float64")
        for lag in LAGS:
            p[f"lag_{lag}"] = quantity.shift(lag)
        # A window skipping the seven days nearest the origin keeps the target
        # day itself out of every statistic.
        shifted = quantity.shift(7)
        for window in ROLLING_WINDOWS:
            p[f"roll_mean_{window}"] = shifted.rolling(window).mean()
            p[f"roll_std_{window}"] = shifted.rolling(window).std()
        dates = pd.DatetimeIndex(p["record_date"])
        p["day_of_week"] = dates.dayofweek
        p["month"] = dates.month
        p["quarter"] = dates.quarter
        p["is_promo_day"] = p["is_promo_day"].astype(int)
        frames.append(p)
    if not frames:
        raise RuntimeError("Khung dữ liệu rỗng, không xây được ma trận đặc trưng.")
    return pd.concat(frames, ignore_index=True)


def add_target(matrix: pd.DataFrame) -> pd.DataFrame:
    out = matrix.copy()
    # feature_row uses the forecast date's calendar and lags at inference.
    out["target"] = out["total_sold_qty"]
    return out


def training_rows(matrix: pd.DataFrame, train_end: pd.Timestamp) -> pd.DataFrame:
    """Rows usable for fitting when nothing after train_end may be consulted.

    A row dated d predicts sales on d. At the origin, sales on train_end are known.
    """
    usable = matrix[matrix["record_date"] <= train_end].dropna(subset=["lag_28", "target"])
    if usable.empty:
        raise RuntimeError(
            f"Không đủ lịch sử huấn luyện đến {train_end.date()}. Cần độ trễ 28 ngày."
        )
    return usable


def fit_models(train: pd.DataFrame):
    """Return (median estimator, {quantile: estimator}) fitted on train only.

    Fitting keeps the DataFrame so feature names match the design rows that
    predict_one_day builds; sklearn warns otherwise.
    """
    from sklearn.ensemble import HistGradientBoostingRegressor

    x = train[FEATURE_COLUMNS]
    y = train["target"].to_numpy(dtype="float64")
    median = HistGradientBoostingRegressor(
        max_iter=250, learning_rate=0.08, early_stopping=False,
        random_state=settings.seed,
    ).fit(x, y)
    quantiles = {}
    for q in (settings.quantile_low, settings.quantile_high):
        quantiles[q] = HistGradientBoostingRegressor(
            loss="quantile", quantile=q, max_iter=200, learning_rate=0.08,
            early_stopping=False, random_state=settings.seed,
        ).fit(x, y)
    return median, quantiles


def feature_row(state: dict, day: pd.Timestamp, promo: dict, key: tuple) -> dict:
    """One design row read exclusively from values dated at or before day-1."""
    row = {
        "day_of_week": day.dayofweek, "month": day.month, "quarter": day.quarter,
        "is_promo_day": int(bool(promo.get((*key, day), False))),
    }
    for lag in LAGS:
        row[f"lag_{lag}"] = state.get(day - pd.Timedelta(days=lag), np.nan)
    for window in ROLLING_WINDOWS:
        span = [day - pd.Timedelta(days=7 + n) for n in range(window)]
        values = [state[d] for d in span if d in state]
        complete = len(values) == window
        row[f"roll_mean_{window}"] = float(np.mean(values)) if complete else np.nan
        row[f"roll_std_{window}"] = float(np.std(values, ddof=1)) if complete else np.nan
    return row


def predict_one_day(median, quantiles: dict, state: dict, day: pd.Timestamp,
                    promo: dict, key: tuple) -> tuple[float, float, float]:
    x = pd.DataFrame([feature_row(state, day, promo, key)])[FEATURE_COLUMNS]
    point = float(np.clip(median.predict(x)[0], 0, None))
    p10 = float(np.clip(quantiles[settings.quantile_low].predict(x)[0], 0, None))
    p90 = float(np.clip(quantiles[settings.quantile_high].predict(x)[0], 0, None))
    # Crossing quantiles are possible on a single row; the interval must stay
    # ordered because the replenishment screen renders it as a range.
    return point, min(p10, point), max(p90, point)


def baseline_prediction(history: pd.DataFrame, future_dates: pd.DatetimeIndex) -> np.ndarray:
    """Same weekday one week back, falling back to that weekday's mean."""
    lookup = history.set_index("record_date")["total_sold_qty"].astype("float64")
    values = []
    for day in future_dates:
        prior = day - pd.Timedelta(days=7)
        if prior in lookup.index:
            values.append(float(lookup.loc[prior]))
            continue
        same_weekday = lookup[lookup.index.dayofweek == day.dayofweek]
        values.append(float(same_weekday.mean()) if len(same_weekday) else 0.0)
    return np.clip(np.asarray(values, dtype="float64"), 0, None)

