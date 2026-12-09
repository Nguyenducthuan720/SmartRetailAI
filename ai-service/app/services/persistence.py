"""PostgreSQL adapter storing AI results, one tenant per transaction.

The service connects as a dedicated role that is not the schema owner and has
no BYPASSRLS. Every transaction pins the owning enterprise with the
retail.ai_tenant setting, and the row-level policies configured during database setup admit
rows only for that tenant, so a caller bug cannot write across enterprises.
Sales history is read through retail.ai_sales_history, a security-definer
function carrying the same check, because the daily view itself follows the
caller's branch grants and the AI role is not a branch member.

The replenishment INSERT relies on the database trigger: it recomputes
forecast_demand from forecast_day and rejects a coverage period the stored
forecast does not fully cover. A rejected proposal raises, and the API layer
turns it into the conflict message NH-02 describes.
"""

from __future__ import annotations

from contextlib import contextmanager
from dataclasses import dataclass
from datetime import date
from typing import Iterable, Iterator, Sequence

import pandas as pd
import psycopg
from psycopg.rows import dict_row

from app.services.replenishment import Proposal

FORECAST_UPSERT = """
INSERT INTO retail.forecast (tenant_id, branch_id, product_id, as_of, model_version)
VALUES (%s, %s, %s, %s, %s)
ON CONFLICT DO NOTHING
"""

DAY_UPSERT = """
INSERT INTO retail.forecast_day
    (tenant_id, branch_id, product_id, as_of, model_version, forecast_date,
     predicted_units, p10, p90)
VALUES (%s, %s, %s, %s, %s, %s, %s, %s, %s)
ON CONFLICT (tenant_id, branch_id, product_id, as_of, model_version, forecast_date)
DO UPDATE SET predicted_units = EXCLUDED.predicted_units,
              p10 = EXCLUDED.p10, p90 = EXCLUDED.p90
"""

PROPOSAL_INSERT = """
INSERT INTO retail.replenishment
    (tenant_id, branch_id, product_id, as_of, model_version,
     available_snapshot, inbound_snapshot, lead_days, coverage_days,
     safety_stock, order_by, reason)
VALUES (%s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s, %s)
RETURNING tenant_id, branch_id, product_id, id, quantity, forecast_demand
"""

HISTORY_SELECT = "SELECT * FROM retail.ai_branch_sales_history(%s, %s)"


@dataclass(frozen=True)
class ForecastDay:
    forecast_date: date
    predicted_units: float
    p10: float | None = None
    p90: float | None = None

    @classmethod
    def from_frame(cls, frame: pd.DataFrame) -> list["ForecastDay"]:
        """Convert one series' rows of latest_forecast() output."""
        days = []
        for row in frame.sort_values("forecast_date").itertuples(index=False):
            p10 = None if pd.isna(row.p10) else float(row.p10)
            p90 = None if pd.isna(row.p90) else float(row.p90)
            days.append(cls(row.forecast_date.date(), float(row.predicted_units), p10, p90))
        return days


class ForecastStore:
    def __init__(self, dsn: str) -> None:
        self.dsn = dsn

    @contextmanager
    def _tenant_cursor(self, tenant_id: str) -> Iterator[psycopg.Cursor]:
        with psycopg.connect(self.dsn, row_factory=dict_row) as conn:
            with conn.transaction():
                with conn.cursor() as cur:
                    cur.execute("SELECT set_config('retail.ai_tenant', %s, true)",
                                (tenant_id,))
                    yield cur

    def write_forecast(self, tenant_id: str, branch_id: str, product_id: str,
                       as_of: date, model_version: str,
                       days: Sequence[ForecastDay]) -> None:
        """Idempotent per (tenant, branch, product, as_of, model_version): a
        rerun refreshes the day values instead of failing on the key."""
        with self._tenant_cursor(tenant_id) as cur:
            self._write_days(cur, (tenant_id, branch_id, product_id, as_of, model_version), days)

    @staticmethod
    def _write_days(cur, key, days):
        cur.execute(FORECAST_UPSERT, key)
        cur.executemany(DAY_UPSERT, [(*key, d.forecast_date, d.predicted_units, d.p10, d.p90)
                                    for d in days])

    def write_proposals(self, tenant_id: str,
                        proposals: Iterable[Proposal], forecasts: pd.DataFrame,
                        *, check_pending: bool = False) -> list[dict]:
        """Store recommendations as proposed; approval stays with the backend
        so the ordering human keeps the branch permission check."""
        stored: list[dict] = []
        with self._tenant_cursor(tenant_id) as cur:
            for p in sorted(proposals, key=lambda row: (row.branch_id, row.product_id)):
                if check_pending:
                    cur.execute("SELECT pg_advisory_xact_lock(hashtextextended(%s, 0))",
                                (f"replenish/{tenant_id}/{p.branch_id}/{p.product_id}",))
                    cur.execute("""SELECT 1 FROM retail.replenishment
                                   WHERE tenant_id=%s AND branch_id=%s AND product_id=%s
                                     AND status='proposed' LIMIT 1""",
                                (tenant_id, p.branch_id, p.product_id))
                    if cur.fetchone():
                        raise ValueError(f"SKU {p.sku} đã có đề xuất chờ duyệt.")
                part = forecasts[(forecasts["tenant_id"] == tenant_id)
                                 & (forecasts["branch_id"] == p.branch_id)
                                 & (forecasts["product_id"] == p.product_id)]
                self._write_days(cur, (tenant_id, p.branch_id, p.product_id, p.as_of, p.model_version),
                                 ForecastDay.from_frame(part))
                cur.execute(PROPOSAL_INSERT, (
                    p.tenant_id, p.branch_id, p.product_id, p.as_of, p.model_version,
                    p.available_snapshot, p.inbound_snapshot, p.lead_days,
                    p.coverage_days, p.safety_stock, p.order_by, p.reason))
                stored.append(cur.fetchone())
        return stored

    def read_history(self, tenant_id: str, branch_id: str) -> pd.DataFrame:
        """Completed business days for active products in the requested branch."""
        with self._tenant_cursor(tenant_id) as cur:
            cur.execute(HISTORY_SELECT, (tenant_id, branch_id))
            rows = cur.fetchall()
        frame = pd.DataFrame(rows)
        if not frame.empty:
            for column in ("tenant_id", "branch_id", "product_id"):
                frame[column] = frame[column].astype(str)
            frame["record_date"] = pd.to_datetime(frame["record_date"])
        return frame

