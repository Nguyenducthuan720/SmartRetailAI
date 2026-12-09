"""Request and response shapes for the forecasting endpoints.

Field names follow the database columns so a client can map a response straight
onto retail.forecast_day and retail.replenishment without renaming. Every
numeric bound mirrors the CHECK constraints in 001-schema.sql: predicted units
are non-negative, coverage_days is at least 1 and never shorter than lead_days.
"""

from __future__ import annotations

from datetime import date
from typing import Literal

from pydantic import BaseModel, Field, model_validator

Source = Literal["auto", "m5", "synthetic"]
OperationalSource = Literal["auto", "m5", "synthetic", "postgres"]


class ForecastRunRequest(BaseModel):
    """Rolling-origin evaluation. Persisting is opt-in because the experiment
    writes the same rows the live forecast would."""

    horizon_days: int = Field(default=7, ge=1, le=28)
    origins: int = Field(default=8, ge=1, le=24)
    source: Source = "auto"


class LatestRequest(ForecastRunRequest):
    source: OperationalSource = "auto"
    tenant_id: str | None = Field(default=None, min_length=1)
    branch_id: str | None = Field(default=None, min_length=1)

    @model_validator(mode="after")
    def complete_scope(self):
        if (self.tenant_id is None) != (self.branch_id is None):
            raise ValueError("tenant_id và branch_id phải được gửi cùng nhau.")
        if self.source == "postgres" and self.tenant_id is None:
            raise ValueError("Nguồn PostgreSQL cần mã doanh nghiệp và chi nhánh.")
        return self


class MetricsRow(BaseModel):
    model_version: str
    demand_group: Literal["slow", "steady"]
    origins: int
    days: int
    mae: float
    bias: float


class ExperimentResponse(BaseModel):
    source: str
    manifest: dict
    metrics: list[MetricsRow]
    artifacts: list[str] = Field(default_factory=list)


class ForecastDay(BaseModel):
    forecast_date: date
    predicted_units: float = Field(ge=0)
    p10: float | None = Field(default=None, ge=0)
    p90: float | None = Field(default=None, ge=0)

    @model_validator(mode="after")
    def ordered_interval(self):
        if self.p10 is not None and self.p90 is not None and self.p10 > self.p90:
            raise ValueError("p10 phải nhỏ hơn hoặc bằng p90.")
        return self


class SeriesForecast(BaseModel):
    tenant_id: str
    branch_id: str
    product_id: str
    sku: str
    as_of: date
    model_version: str
    days: list[ForecastDay]


class LatestForecastResponse(BaseModel):
    source: str
    as_of: date
    horizon_days: int
    model_version: str
    persisted: bool
    series: list[SeriesForecast]


class StockSnapshot(BaseModel):
    """What the backend knows about one SKU at the moment of the decision."""

    tenant_id: str
    branch_id: str
    product_id: str
    available: int = Field(ge=0)
    inbound: int = Field(default=0, ge=0)
    lead_days: int | None = Field(default=None, ge=0, le=90)


class ProposeRequest(BaseModel):
    snapshots: list[StockSnapshot] = Field(min_length=1, max_length=2000)
    horizon_days: int = Field(default=10, ge=1, le=28)
    coverage_days: int | None = Field(default=None, ge=1, le=28)
    lead_days: int = Field(default=7, ge=0, le=90)
    safety_stock: int | None = Field(default=None, ge=0, le=100000)
    source: OperationalSource = "auto"
    persist: bool = True

    @model_validator(mode="after")
    def coverage_covers_lead(self):
        if self.coverage_days is not None and self.coverage_days < self.lead_days:
            raise ValueError("coverage_days phải lớn hơn hoặc bằng lead_days.")
        return self


class ProposalOut(BaseModel):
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
    replenishment_id: str | None = None


class ProposalResponse(BaseModel):
    source: str
    persisted: bool
    proposals: list[ProposalOut]
    skipped: int = Field(description="Series without a shortfall or without full coverage.")


class ErrorResponse(BaseModel):
    message: str

