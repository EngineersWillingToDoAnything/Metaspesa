# pyright: strict
from collections.abc import AsyncGenerator

from application.abstractions import MarketWebScraper
from application.raw_market_observations import (
    MarketProductObservation,
    MarketScrapeCompleted,
    MarketScrapeEvent,
)


class MarketNotConfiguredError(ValueError):
    pass


class ScrapeMarketObservationsQueryHandler:
    def __init__(self, market_web_scrapers: dict[str, MarketWebScraper]) -> None:
        self.__market_web_scrapers = market_web_scrapers

    def handle(
        self, market_name: str, postal_code: str
    ) -> AsyncGenerator[MarketScrapeEvent]:
        """Validate the market before returning a lazy extraction stream."""
        scraper = self.__market_web_scrapers.get(market_name)
        if scraper is None:
            raise MarketNotConfiguredError("Market is not configured for scraping")

        return self.__scrape(scraper, postal_code)

    async def __scrape(
        self, scraper: MarketWebScraper, postal_code: str
    ) -> AsyncGenerator[MarketScrapeEvent]:
        await scraper.set_location(postal_code)
        categories = await scraper.get_categories()
        observation_count = 0
        category_count = 0

        for category in categories:
            subcategories = await scraper.get_subcategories(category)
            for subcategory in subcategories:
                products = await scraper.scrape_subcategory(subcategory)
                for product in products:
                    observation_count += 1
                    yield MarketProductObservation(product, category, subcategory.name)
            category_count += 1

        yield MarketScrapeCompleted(observation_count, category_count)
