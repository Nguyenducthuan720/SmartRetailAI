"""HTTP surface for requirement AI-01 and NH-01/NH-02.

Three routes, all returning the shapes in app.schemas.ai:

* POST /experiment  rolling-origin evaluation, writes CSV artifacts, optional
  persistence of the newest origin's forecast.
* POST /latest      one forward run at the newest observed date.
* POST /propose     replenishment recommendations from caller-supplied stock
  snapshots, persisted as proposed rows when a database is configured.

The service is reachable only from the backend container, so no auth lives here.
Authorization stays where it already is: the backend validates the session and
the branch grant before forwarding a snapshot request.
"""

from __future__ import annotations

import logging
from dataclasses import replace
from datetime import date

import pandas as pd
import psycopg
from fastapi import APIRouter, HTTPException

from app.core.config import settings
from app.schemas.ai import (
    ExperimentResponse,
    ForecastRunRequest,
    LatestForecastResponse,
    LatestRequest,
    MetricsRow,
    ProposalOut,
    ProposalResponse,
    ProposeRequest,
    SeriesForecast,
)
from app.services.forecasting import latest_forecast, run_experiment
from app.services.replenishment import propose_many, to_frame
from app.services.features import LAGS
from app.services.series import SeriesBundle, load_series

router = APIRouter(prefix="/forecasting", tags=["forecasting"])
log = logging.getLogger("smartretail.ai")


def _bundle(source: str):
    try:
        return load_series(force_source=None if source == "auto" else source)
    except FileNotFoundError as e:
        raise HTTPException(status_code=424, detail=str(e)) from e
    except RuntimeError as e:
        raise HTTPException(status_code=422, detail=str(e)) from e


@router.post("/experiment", response_model=ExperimentResponse)
def experiment(request: ForecastRunRequest) -> ExperimentResponse:
    bundle = _bundle(request.source)
    try:
        result = run_experiment(bundle, horizon_days=request.horizon_days,
                               origins=request.origins)
    except RuntimeError as e:
        raise HTTPException(status_code=422, detail=str(e)) from e

    artifacts = _write_artifacts(result)
    persisted = _persist_latest(bundle, result)
    manifest = dict(result.manifest)
    manifest["source"] = bundle.manifest.get("source", "unknown")
    manifest["persisted"] = persisted
    return ExperimentResponse(
        source=manifest["source"],
        manifest=manifest,
        metrics=[MetricsRow(**row) for row in result.summary().to_dict("records")],
        artifacts=artifacts,
    )


def _live_bundle(tenant: str, branch: str) -> SeriesBundle:
    store = _store()
    if store is None:
        raise HTTPException(503, "AI Service chưa được cấu hình AI__DatabaseUrl để đọc lịch sử bán hàng.")
    try:
        frame = store.read_history(tenant, branch)
    except psycopg.Error as exc:
        raise HTTPException(503, "Không đọc được lịch sử PostgreSQL. Kiểm tra kết nối và trạng thái dịch vụ setup.") from exc
    minimum = max(settings.min_history_days, max(LAGS) + 1)
    if not frame.empty:
        eligible = frame.groupby("product_id")["record_date"].transform("nunique") >= minimum
        frame = frame.loc[eligible]
    if frame.empty:
        raise HTTPException(422, f"Chi nhánh chưa có SKU đủ {minimum} ngày lịch sử đã kết thúc để dự báo.")
    return SeriesBundle(frame, {"source": "postgres"})


@router.post("/latest", response_model=LatestForecastResponse)
def latest(request: LatestRequest) -> LatestForecastResponse:
    bundle = (_live_bundle(request.tenant_id, request.branch_id)
              if request.source == "postgres" else _bundle(request.source))
    if request.tenant_id is not None and request.source != "postgres":
        data = bundle.frame
        scoped = data[(data["tenant_id"] == request.tenant_id) & (data["branch_id"] == request.branch_id)]
        if scoped.empty:
            raise HTTPException(status_code=422, detail="Nguồn dữ liệu chưa có lịch sử cho chi nhánh này.")
        bundle = replace(bundle, frame=scoped)
    try:
        frame = latest_forecast(bundle, horizon_days=request.horizon_days)
    except RuntimeError as e:
        raise HTTPException(status_code=422, detail=str(e)) from e

    persisted = _persist_frame(frame)
    return LatestForecastResponse(
        source=bundle.manifest.get("source", "unknown"),
        as_of=frame["as_of"].iloc[0].date(),
        horizon_days=request.horizon_days,
        model_version=settings.model_version,
        persisted=persisted,
        series=_group_series(frame),
    )


@router.post("/propose", response_model=ProposalResponse)
def propose(request: ProposeRequest) -> ProposalResponse:
    snapshots = pd.DataFrame([s.model_dump() for s in request.snapshots])
    keys = ["tenant_id", "branch_id", "product_id"]
    if snapshots.duplicated(keys).any():
        raise HTTPException(status_code=422, detail="Trùng số liệu tồn kho cho cùng sản phẩm và chi nhánh.")
    if request.source == "postgres":
        scopes = snapshots[["tenant_id", "branch_id"]].drop_duplicates()
        if len(scopes) != 1:
            raise HTTPException(422, "Mỗi yêu cầu PostgreSQL chỉ được tính cho một doanh nghiệp và chi nhánh.")
        bundle = _live_bundle(*scopes.iloc[0])
    else:
        bundle = _bundle(request.source)
    scoped = bundle.frame.merge(snapshots[keys], on=keys, how="inner", validate="many_to_one")
    if scoped.empty:
        if request.source == "postgres":
            raise HTTPException(422, "Sản phẩm đã chọn chưa có đủ lịch sử theo dõi tại chi nhánh này.")
        return ProposalResponse(source=bundle.manifest["source"], persisted=False,
                                proposals=[], skipped=len(snapshots))
    horizon = max(request.horizon_days, request.coverage_days or 0)
    if request.source == "postgres":
        longest_lead = int(snapshots["lead_days"].fillna(request.lead_days).max())
        if longest_lead > (request.coverage_days or 28):
            raise HTTPException(422, "Thời gian giao hàng của sản phẩm vượt kỳ dự báo được chọn.")
        horizon = max(horizon, request.coverage_days or settings.coverage_days, longest_lead)
    else:
        bundle = replace(bundle, frame=scoped)
    try:
        frame = latest_forecast(bundle, horizon_days=horizon)
    except RuntimeError as e:
        raise HTTPException(status_code=422, detail=str(e)) from e

    proposals = propose_many(
        frame, snapshots,
        coverage_days=request.coverage_days, lead_days=request.lead_days,
        safety_stock=request.safety_stock,
    )
    stored = (_persist_proposals(proposals, frame, check_pending=request.source == "postgres")
              if request.persist else [])
    by_key = {(str(p["tenant_id"]), str(p["branch_id"]), str(p["product_id"])): p for p in stored}
    rows = []
    for p in proposals:
        payload = ProposalOut(**vars(p))
        match = by_key.get((p.tenant_id, p.branch_id, p.product_id))
        if match:
            payload.replenishment_id = str(match["id"])
            payload.quantity = match["quantity"]
            payload.forecast_demand = float(match["forecast_demand"])
        rows.append(payload)
    return ProposalResponse(
        source=bundle.manifest.get("source", "unknown"),
        persisted=bool(stored),
        proposals=rows,
        skipped=len(snapshots) - len(proposals),
    )


def _group_series(frame: pd.DataFrame) -> list[SeriesForecast]:
    out = []
    for key, part in frame.groupby(["tenant_id", "branch_id", "product_id"], sort=False):
        days = [{
            "forecast_date": r.forecast_date.date(),
            "predicted_units": float(r.predicted_units),
            "p10": None if pd.isna(r.p10) else float(r.p10),
            "p90": None if pd.isna(r.p90) else float(r.p90),
        } for r in part.sort_values("forecast_date").itertuples(index=False)]
        first = part.iloc[0]
        out.append(SeriesForecast(
            tenant_id=str(first["tenant_id"]), branch_id=str(first["branch_id"]),
            product_id=str(first["product_id"]), sku=str(first["sku"]),
            as_of=first["as_of"].date(), model_version=str(first["model_version"]),
            days=days,
        ))
    return out


def _write_artifacts(result) -> list[str]:
    settings.artifacts_dir.mkdir(parents=True, exist_ok=True)
    stamp = date.today().isoformat()
    paths = []
    for name, frame in (("forecasts", result.forecasts), ("metrics", result.metrics)):
        path = settings.artifacts_dir / f"{name}-{stamp}.csv"
        frame.to_csv(path, index=False)
        paths.append(str(path))
    (settings.artifacts_dir / f"manifest-{stamp}.json").write_text(
        pd.Series(result.manifest).to_json(), encoding="utf-8")
    return paths


def _store():
    if not settings.database_url:
        return None
    from app.services.persistence import ForecastStore
    return ForecastStore(settings.database_url)


def _persist_latest(bundle, result) -> bool:
    store = _store()
    if store is None:
        return False
    newest = result.origins[-1]
    frame = result.forecasts[result.forecasts["as_of"] == newest]
    frame = frame[frame["model_version"] == settings.model_version]
    return _persist_frame(frame)


def _persist_frame(frame: pd.DataFrame) -> bool:
    store = _store()
    if store is None or frame.empty:
        return False
    from app.services.persistence import ForecastDay
    for key, part in frame.groupby(["tenant_id", "branch_id", "product_id"], sort=False):
        first = part.iloc[0]
        store.write_forecast(
            str(first["tenant_id"]), str(first["branch_id"]), str(first["product_id"]),
            first["as_of"].date(), str(first["model_version"]),
            ForecastDay.from_frame(part),
        )
    return True


def _persist_proposals(proposals, forecasts, *, check_pending=False) -> list[dict]:
    store = _store()
    if store is None or not proposals:
        return []
    by_tenant: dict[str, list] = {}
    for p in proposals:
        by_tenant.setdefault(p.tenant_id, []).append(p)
    stored: list[dict] = []
    for tenant_id, group in by_tenant.items():
        try:
            stored.extend(store.write_proposals(tenant_id, group, forecasts, check_pending=check_pending))
        except ValueError as e:
            raise HTTPException(409, str(e)) from e
        except Exception as e:  # noqa: BLE001 - surfaced to the caller as 409
            log.warning("Không lưu được đề xuất cho %s: %s", tenant_id, e)
            raise HTTPException(status_code=409,
                                detail="Không thể lưu đề xuất và dự báo tương ứng cho kỳ nhập hàng.") from e
    return stored

