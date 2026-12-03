# pyright: strict
import logging
import os
from collections.abc import AsyncGenerator
from contextlib import asynccontextmanager

from dishka.integrations.fastapi import setup_dishka
from fastapi import FastAPI
from fastapi_problem_details import init_app

from api.errors import (
    category_not_found,
    market_not_configured,
    not_implemented,
    unexpected_error,
)
from api.routes.market_categories import router
from application.market_errors import CategoryNotFoundError, MarketNotConfiguredError
from dependency_injection import create_container
from infrastructure.telemetry.otel import setup_telemetry


def create_app() -> FastAPI:
    container = create_container()

    @asynccontextmanager
    async def lifespan(_: FastAPI) -> AsyncGenerator[None]:
        logging.basicConfig(level=os.getenv("LOG_LEVEL", "INFO"))
        setup_telemetry(os.getenv("OTEL_EXPORTER_OTLP_ENDPOINT"))
        try:
            yield
        finally:
            await container.close()

    app = FastAPI(title="Metaspesa Scraper API", version="1.0.0", lifespan=lifespan)
    setup_dishka(container, app)
    init_app(app)
    app.add_exception_handler(MarketNotConfiguredError, market_not_configured)
    app.add_exception_handler(CategoryNotFoundError, category_not_found)
    app.add_exception_handler(NotImplementedError, not_implemented)
    app.add_exception_handler(Exception, unexpected_error)
    app.include_router(router, responses=app.router.responses)
    return app


app = create_app()
