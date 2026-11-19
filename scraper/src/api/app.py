# pyright: strict
from fastapi import FastAPI
from fastapi_problem_details import init_app

from api.errors import market_not_configured, not_implemented, unexpected_error
from api.openapi import register_api_schemas
from api.routes.market_observations import router
from application.use_cases import MarketNotConfiguredError


def create_app() -> FastAPI:
    app = FastAPI(title="Metaspesa Scraper API", version="1.0.0")
    init_app(app)
    app.add_exception_handler(MarketNotConfiguredError, market_not_configured)
    app.add_exception_handler(NotImplementedError, not_implemented)
    app.add_exception_handler(Exception, unexpected_error)
    app.include_router(router, responses=app.router.responses)
    register_api_schemas(app)
    return app


app = create_app()
