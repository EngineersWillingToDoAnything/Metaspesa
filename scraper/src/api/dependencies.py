# pyright: strict
from collections.abc import AsyncIterator
from typing import Annotated

from fastapi import Depends

from application.abstractions import MarketWebScraper
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    ScrapeCategoryProductsQueryHandler,
)
from config import load_config
from dependency_injection import create_market_web_scrapers, create_web_driver


async def get_market_web_scrapers() -> AsyncIterator[dict[str, MarketWebScraper]]:
    settings = load_config()
    web_driver = await create_web_driver()
    try:
        yield create_market_web_scrapers(settings, web_driver)
    finally:
        await web_driver.quit()


MarketScrapers = Annotated[
    dict[str, MarketWebScraper], Depends(get_market_web_scrapers, scope="function")
]


def get_market_categories_handler(
    scrapers: MarketScrapers,
) -> GetMarketCategoriesQueryHandler:
    return GetMarketCategoriesQueryHandler(scrapers)


def get_category_products_handler(
    scrapers: MarketScrapers,
) -> ScrapeCategoryProductsQueryHandler:
    return ScrapeCategoryProductsQueryHandler(scrapers)
