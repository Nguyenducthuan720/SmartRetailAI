from __future__ import annotations

import os
from dataclasses import dataclass, field
from pathlib import Path

SERVICE_ROOT = Path(__file__).resolve().parents[2]
WORKSPACE_ROOT = SERVICE_ROOT.parent


def _int(name: str, default: int) -> int:
    raw = os.environ.get(name)
    return int(raw) if raw not in (None, "") else default


def _float(name: str, default: float) -> float:
    raw = os.environ.get(name)
    return float(raw) if raw not in (None, "") else default


def _path(name: str, default: Path) -> Path:
    raw = os.environ.get(name)
    return Path(raw).expanduser() if raw not in (None, "") else default


@dataclass(frozen=True)
class Settings:
    """Runtime knobs. Every value has a documented default so the experiment
    stays reproducible without a .env file."""

    horizon_days: int = field(default_factory=lambda: _int("AI__HorizonDays", 7))
    origin_count: int = field(default_factory=lambda: _int("AI__OriginCount", 8))
    min_history_days: int = field(default_factory=lambda: _int("AI__MinHistoryDays", 56))
    slow_moving_threshold: float = field(
        default_factory=lambda: _float("AI__SlowMovingThreshold", 1.0)
    )
    seed: int = field(default_factory=lambda: _int("AI__Seed", 42))

    # Simulation parameters that the thesis must publish alongside results.
    lead_days: int = field(default_factory=lambda: _int("AI__LeadDays", 7))
    coverage_days: int = field(default_factory=lambda: _int("AI__CoverageDays", 10))
    safety_weeks: float = field(default_factory=lambda: _float("AI__SafetyWeeks", 1.0))
    initial_stock_units: int = field(default_factory=lambda: _int("AI__InitialStockUnits", 40))
    reorder_point_units: int = field(default_factory=lambda: _int("AI__ReorderPointUnits", 12))
    reorder_quantity_units: int = field(default_factory=lambda: _int("AI__ReorderQuantityUnits", 24))

    dataset_dir: Path = field(default_factory=lambda: _path("AI__DatasetDir", WORKSPACE_ROOT / "datasets"))
    m5_dir: Path = field(default_factory=lambda: _path("AI__M5Dir", WORKSPACE_ROOT / "datasets" / "m5"))
    artifacts_dir: Path = field(default_factory=lambda: _path("AI__ArtifactsDir", SERVICE_ROOT / "artifacts"))
    models_dir: Path = field(default_factory=lambda: _path("AI__ModelsDir", SERVICE_ROOT / "models"))

    database_url: str = field(default_factory=lambda: os.environ.get("AI__DatabaseUrl", ""))
    service_role: str = field(default_factory=lambda: os.environ.get("AI__ServiceRole", "retail_ai"))
    service_subject: str = field(default_factory=lambda: os.environ.get("AI__ServiceSubject", ""))
    business_timezone: str = field(default_factory=lambda: os.environ.get("AI__TimeZone", "Asia/Ho_Chi_Minh"))

    # Estimator names stay explicit so a result row can never be confused with
    # a model that was not actually fitted.
    baseline_version: str = "baseline-weekday-mean"
    model_version: str = "hgb-lags-v1"
    quantile_low: float = field(default_factory=lambda: _float("AI__QuantileLow", 0.10))
    quantile_high: float = field(default_factory=lambda: _float("AI__QuantileHigh", 0.90))


settings = Settings()

