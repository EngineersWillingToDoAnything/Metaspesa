# pyright: strict
from collections.abc import AsyncIterator

from application.use_cases import ScrapeMarketObservationsQueryHandler
from config import load_config
from dependency_injection import create_market_observations_handler, create_web_driver


async def get_market_observations_handler() -> AsyncIterator[
    ScrapeMarketObservationsQueryHandler
]:
    settings = load_config()
    web_driver = await create_web_driver()
    try:
        yield create_market_observations_handler(settings, web_driver)
    finally:
        await web_driver.quit()
