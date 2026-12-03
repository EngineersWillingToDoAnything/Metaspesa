from collections.abc import Callable

from application.abstractions import MarketWebScraper
from config import AppConfig
from infrastructure.market_scrapers.alcampo_web_scraper import AlcampoWebScraper
from infrastructure.market_scrapers.market_names import ALCAMPO, MERCADONA
from infrastructure.market_scrapers.mercadona_web_scraper import MercadonaWebScraper
from infrastructure.web_driver import WebDriver


class MarketWebScraperFactory:
    def __init__(self, settings: AppConfig, web_driver: WebDriver) -> None:
        self.__factories: dict[str, Callable[[], MarketWebScraper]] = {
            MERCADONA: lambda: MercadonaWebScraper(web_driver),
            ALCAMPO: lambda: AlcampoWebScraper(web_driver, settings.scrapers),
        }

    def create(self, market_name: str) -> MarketWebScraper:
        factory = self.__factories.get(market_name)
        if factory is None:
            raise ValueError(f"Unsupported market: {market_name}")
        return factory()

    def create_all(self) -> dict[str, MarketWebScraper]:
        return {name: factory() for name, factory in self.__factories.items()}
