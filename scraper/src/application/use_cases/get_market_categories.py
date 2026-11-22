# pyright: strict
from application.abstractions import MarketWebScraper
from application.market_errors import MarketNotConfiguredError


class GetMarketCategoriesQueryHandler:
    def __init__(self, market_web_scrapers: dict[str, MarketWebScraper]) -> None:
        self.__market_web_scrapers = market_web_scrapers

    async def handle(self, market_name: str, postal_code: str) -> list[str]:
        scraper = self.__market_web_scrapers.get(market_name)
        if scraper is None:
            raise MarketNotConfiguredError("Market is not configured for scraping")

        await scraper.set_location(postal_code)
        return await scraper.get_categories()
