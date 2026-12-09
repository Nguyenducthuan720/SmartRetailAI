"""FastAPI entrypoint for the SmartRetailAI forecasting service.

Run locally with:
    .venv/Scripts/python.exe -m uvicorn app.main:app --port 8000

The service holds no session state. The backend forwards requests after it has
checked the user's bearer token and branch grant, so this process only needs to be
reachable from the backend host.
"""

from __future__ import annotations

import logging

from fastapi import FastAPI
from fastapi.responses import JSONResponse

from app.api.forecasting import router
from app.core.config import settings

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s %(message)s")

app = FastAPI(
    title="SmartRetailAI AI service",
    version="1.0.0",
    summary="Demand forecasting and replenishment recommendations.",
)
app.include_router(router, prefix="/api")


@app.get("/healthz")
def health() -> JSONResponse:
    return JSONResponse({
        "status": "ok",
        "horizon_days": settings.horizon_days,
        "model_version": settings.model_version,
        "baseline_version": settings.baseline_version,
        "database_configured": bool(settings.database_url),
        "m5_available": (settings.m5_dir / "calendar.csv").is_file()
        and (settings.m5_dir / "sales_train_evaluation.csv").is_file(),
    })


@app.exception_handler(ValueError)
def bad_request(_, exc: ValueError) -> JSONResponse:
    return JSONResponse({"message": str(exc)}, status_code=400)

