from collections.abc import AsyncIterator

from dishka import AsyncContainer, Provider, Scope, make_async_container, provide

from application.abstractions import MarketWebScraper, SecretVault
from application.authentication import TokenAuthenticator
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    ScrapeCategoryProductsQueryHandler,
)
from config import AppConfig, load_config
from infrastructure.market_scrapers.market_web_scraper_factory import (
    MarketWebScraperFactory,
)
from infrastructure.playwright_driver import PlaywrightDriver
from infrastructure.secrets import LocalSecretVault
from infrastructure.shared_token_authenticator import SharedTokenAuthenticator
from infrastructure.telemetry.instrumented_playwright_driver import (
    InstrumentedPlaywrightDriver,
)
from infrastructure.web_driver import WebDriver


class ScraperProvider(Provider):
    scope = Scope.APP

    @provide
    def settings(self) -> AppConfig:
        return load_config()

    secret_vault = provide(LocalSecretVault, provides=SecretVault)

    @provide
    def token_authenticator(self, secret_vault: SecretVault) -> TokenAuthenticator:
        return SharedTokenAuthenticator(secret_vault, "scraper_api_token")


class ScrapingProvider(Provider):
    scope = Scope.REQUEST

    categories_handler = provide(GetMarketCategoriesQueryHandler)
    products_handler = provide(ScrapeCategoryProductsQueryHandler)

    @provide
    async def web_driver(self) -> AsyncIterator[WebDriver]:
        raw_driver = await PlaywrightDriver.create(headless=True)
        driver = InstrumentedPlaywrightDriver(raw_driver)
        try:
            yield driver
        finally:
            await driver.quit()

    @provide
    def market_web_scrapers(
        self, settings: AppConfig, web_driver: WebDriver
    ) -> dict[str, MarketWebScraper]:
        factory = MarketWebScraperFactory(settings, web_driver)
        return factory.create_all()


def create_container() -> AsyncContainer:
    return make_async_container(ScraperProvider(), ScrapingProvider())
