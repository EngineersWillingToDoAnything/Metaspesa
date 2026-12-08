# pyright: strict
from application.abstractions import MarketWebScraper
from application.market_errors import CategoryNotFoundError, MarketNotConfiguredError
from application.raw_market_observations import MarketProductObservation


class ScrapeCategoryProductsQueryHandler:
    def __init__(self, market_web_scrapers: dict[str, MarketWebScraper]) -> None:
        self.__market_web_scrapers = market_web_scrapers

    async def handle(
        self, market_name: str, postal_code: str, category_name: str
    ) -> list[MarketProductObservation]:
        scraper = self.__market_web_scrapers.get(market_name)
        if scraper is None:
            raise MarketNotConfiguredError("Market is not configured for scraping")

        await scraper.set_location(postal_code)
        categories = await scraper.get_categories()
        if category_name not in categories:
            raise CategoryNotFoundError("Category was not found in the market")

        observations: list[MarketProductObservation] = []
        subcategories = await scraper.get_subcategories(category_name)
        for subcategory in subcategories:
            products = await scraper.scrape_subcategory(subcategory)
            for product in products:
                observations.append(
                    MarketProductObservation(product, category_name, subcategory.name)
                )

        return observations
