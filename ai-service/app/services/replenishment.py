"""Replenishment recommendations for requirements NH-01 and NH-02.

The arithmetic mirrors the database contract so a proposal written from Python
passes the same checks the trigger enforces: coverage_days >= lead_days, every
day of the coverage period carries a forecast, and quantity is the rounded-up
shortfall after available and inbound units.

Nothing here touches PostgreSQL. Available stock, inbound units and the safety
buffer arrive as plain numbers, which keeps the rule testable offline, including
the acceptance scenario of NH-02: demand 20, safety 3, available 8, inbound 5
must yield exactly 10 units. persistence.py stays a thin adapter.
"""

from __future__ import annotations

import math
from dataclasses import dataclass
from datetime import date, timedelta

import pandas as pd

from app.core.config import settings

SERIES_KEYS = ["tenant_id", "branch_id", "product_id"]
REASON_TEMPLATE = (
    "Kỳ bảo đảm {coverage} ngày (giao {lead} ngày): nhu cầu dự báo {demand:.2f}, "
    "tồn an toàn {safety}, còn có thể bán {available}, đang về kịp kỳ {inbound}, "
    "thiếu {shortfall:.2f} đơn vị. Ngày cần đặt {order_by}."
)
PROPOSAL_COLUMNS = [
    "tenant_id", "branch_id", "product_id", "sku", "as_of", "model_version",
    "available_snapshot", "inbound_snapshot", "lead_days", "coverage_days",
    "forecast_demand", "safety_stock", "order_by", "quantity", "reason",
]


@dataclass(frozen=True)
class Proposal:
    tenant_id: str
    branch_id: str
    product_id: str
    sku: str
    as_of: date
    model_version: str
    available_snapshot: int
    inbound_snapshot: int
    lead_days: int
    coverage_days: int
    forecast_demand: float
    safety_stock: int
    order_by: date
    quantity: int
    reason: str


def safety_stock_units(daily: pd.Series, *, lead_days: int,
                       safety_weeks: float = settings.safety_weeks) -> int:
    """Buffer over the lead time: the larger of a service-level term and a
    fraction of a week of average demand. Callers may pass an explicit buffer to
    propose() instead, which is how the NH-02 acceptance numbers are pinned."""
    values = pd.to_numeric(daily, errors="coerce").dropna().astype("float64")
    if values.empty:
        return 0
    mean = float(values.mean())
    spread = float(values.tail(max(lead_days * 2, 7)).std(ddof=1)) if len(values) > 1 else 0.0
    statistical = 1.65 * spread * math.sqrt(max(lead_days, 1))
    periodic = safety_weeks * mean * 7.0
    return int(math.ceil(max(statistical, periodic)))


def propose(frame: pd.DataFrame, *, available: int, inbound: int = 0,
            lead_days: int | None = None, coverage_days: int | None = None,
            safety_stock: int | None = None,
            safety_weeks: float = settings.safety_weeks,
            as_of: date | pd.Timestamp | None = None) -> Proposal | None:
    """One series' forecast rows in, one recommendation out.

    frame needs forecast_date and predicted_units, plus the series keys, sku and
    model_version repeated on every row. Returns None when the forecast does not
    cover the whole period (NH-02 asks for more forecast rather than a smaller
    order) or when nothing is short.
    """
    lead = settings.lead_days if lead_days is None else int(lead_days)
    coverage = max(settings.coverage_days, lead) if coverage_days is None else int(coverage_days)
    if coverage < lead:
        raise ValueError("coverage_days phải lớn hơn hoặc bằng lead_days.")
    if available < 0 or inbound < 0:
        raise ValueError("Tồn và hàng đang về không âm.")
    if frame.empty:
        return None

    work = frame.copy()
    work["forecast_date"] = pd.to_datetime(work["forecast_date"])
    origin = (pd.Timestamp(as_of).normalize() if as_of is not None
              else work["forecast_date"].min() - pd.Timedelta(days=1))
    work = work[(work["forecast_date"] > origin)
                 & (work["forecast_date"] <= origin + pd.Timedelta(days=coverage))]
    if work.empty:
        return None

    required = [origin + pd.Timedelta(days=n) for n in range(1, coverage + 1)]
    by_day = {d: float(u) for d, u in zip(work["forecast_date"], work["predicted_units"])}
    if any(day not in by_day for day in required):
        return None

    demand = float(sum(by_day[day] for day in required))
    if safety_stock is not None:
        buffer = int(safety_stock)
    elif "history_units" in work:
        buffer = safety_stock_units(work["history_units"], lead_days=lead,
                                    safety_weeks=safety_weeks)
    else:
        buffer = int(math.ceil(safety_weeks * demand / coverage * 7.0))

    shortfall = demand + buffer - available - inbound
    quantity = int(math.ceil(shortfall))
    if quantity <= 0:
        return None

    need_by = order_by(origin.date(), required, by_day, available + inbound, buffer, lead)
    first = work.iloc[0]
    return Proposal(
        tenant_id=str(first["tenant_id"]),
        branch_id=str(first["branch_id"]),
        product_id=str(first["product_id"]),
        sku=str(first.get("sku", "")),
        as_of=origin.date(),
        model_version=str(first["model_version"]),
        available_snapshot=int(available),
        inbound_snapshot=int(inbound),
        lead_days=lead,
        coverage_days=coverage,
        forecast_demand=demand,
        safety_stock=buffer,
        order_by=need_by,
        quantity=quantity,
        reason=REASON_TEMPLATE.format(
            coverage=coverage, lead=lead, demand=demand, safety=buffer,
            available=available, inbound=inbound, shortfall=shortfall,
            order_by=need_by.isoformat(),
        ),
    )


def order_by(as_of: date, days: list[pd.Timestamp], by_day: dict, opening: int,
             buffer: int, lead_days: int) -> date:
    """First day the projected balance falls under the buffer, walked back by the
    lead time and clamped to as_of so a recommendation never asks for an order
    in the past. This is the 'thời điểm cần đặt' of NH-01."""
    balance = float(opening)
    breach: date | None = None
    for day in days:
        balance -= float(by_day[day])
        if balance < buffer:
            breach = day.date()
            break
    if breach is None:
        return as_of
    return max(breach - timedelta(days=lead_days), as_of)


def propose_many(forecasts: pd.DataFrame, snapshots: pd.DataFrame, **kwargs) -> list[Proposal]:
    """forecasts: one forward run per series. snapshots: one row per series with
    available and optionally inbound and lead_days, the shape the backend sends."""
    if forecasts.empty or snapshots.empty:
        return []
    merged = forecasts.merge(snapshots, on=SERIES_KEYS, how="inner")
    out: list[Proposal] = []
    for _, part in merged.groupby(SERIES_KEYS, sort=False):
        row = part.iloc[0]
        # A snapshot may carry its own lead time; it wins over the request-wide
        # default that arrives through kwargs.
        overrides = dict(kwargs)
        if "lead_days" in part.columns and pd.notna(row.get("lead_days")):
            overrides["lead_days"] = int(row["lead_days"])
        proposal = propose(
            part,
            available=int(row["available"]),
            inbound=int(row.get("inbound", 0) or 0),
            **overrides,
        )
        if proposal is not None:
            out.append(proposal)
    return out


def to_frame(proposals: list[Proposal]) -> pd.DataFrame:
    if not proposals:
        return pd.DataFrame(columns=PROPOSAL_COLUMNS)
    return pd.DataFrame([vars(p) for p in proposals], columns=PROPOSAL_COLUMNS)

