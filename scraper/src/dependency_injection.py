import logging
import os
from collections.abc import AsyncIterator

import httpx
from dishka import AsyncContainer, Provider, Scope, make_async_container, provide

from application.abstractions import (
    Clock,
    FallbackProductRepository,
    MarketWebScraper,
    ProductRepository,
    SecretVault,
)
from application.authentication import TokenAuthenticator
from application.product_processors import (
    BrandExtractor,
    BrandSimplifier,
    ProductProcessor,
    QuantityRedundancyRemover,
    QuantityUnitOfMeasureExtractor,
    StringSanitizer,
)
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    RetryFailedSavesCommandHandler,
    ScrapeCategoryProductsQueryHandler,
    ScrapeMarketsCommandHandler,
)
from config import AppConfig, load_config
from infrastructure.local_storage import CsvProductRepository
from infrastructure.market_scrapers.market_web_scraper_factory import (
    MarketWebScraperFactory,
)
from infrastructure.playwright_driver import PlaywrightDriver
from infrastructure.rest.rest_product_repository import RestProductRepository
from infrastructure.secrets import LocalSecretVault, SecretNotFoundError
from infrastructure.shared_token_authenticator import SharedTokenAuthenticator
from infrastructure.system_clock import SystemClock
from infrastructure.telemetry.instrumented_playwright_driver import (
    InstrumentedPlaywrightDriver,
)
from infrastructure.web_driver import WebDriver

_logger = logging.getLogger(__name__)


class ScraperProvider(Provider):
    scope = Scope.APP

    @provide
    def settings(self) -> AppConfig:
        return load_config()

    secret_vault = provide(LocalSecretVault, provides=SecretVault)
    clock = provide(SystemClock, provides=Clock)

    @provide
    def token_authenticator(self, secret_vault: SecretVault) -> TokenAuthenticator:
        return SharedTokenAuthenticator(secret_vault, "scraper_api_token")

    @provide
    async def http_client(self) -> AsyncIterator[httpx.AsyncClient]:
        async with httpx.AsyncClient(
            base_url=os.getenv("REST_API_URL") or "http://localhost:4001/api/v1",
            timeout=10,
        ) as client:
            yield client

    @provide
    def product_processor(self, settings: AppConfig) -> ProductProcessor:
        first_processor = StringSanitizer()
        first_processor.next(QuantityUnitOfMeasureExtractor()).next(
            QuantityRedundancyRemover()
        ).next(BrandSimplifier(settings.processor.replacements)).next(
            BrandExtractor(settings.processor.known_brands)
        )
        return first_processor

    @provide
    def main_repository(
        self,
        settings: AppConfig,
        http_client: httpx.AsyncClient,
        vault: SecretVault,
    ) -> ProductRepository:
        try:
            username = vault.read_secret(settings.credentials.username_secret)
            password = vault.read_secret(settings.credentials.password_secret)
        except SecretNotFoundError:
            _logger.warning(
                "Scraper credentials were not found; "
                "continuing with empty credentials. "
                "Repository authentication will fail unless the server accepts them.",
                extra={
                    "username_secret": settings.credentials.username_secret,
                    "password_secret": settings.credentials.password_secret,
                },
            )
            username = ""
            password = ""
        return RestProductRepository(
            http_client,
            username,
            password,
        )

    @provide
    def fallback_repository(self, settings: AppConfig) -> FallbackProductRepository:
        return CsvProductRepository(settings.fallback_persistence.folder_path)


class ScrapingProvider(Provider):
    scope = Scope.REQUEST

    scrape_handler = provide(ScrapeMarketsCommandHandler)
    retry_handler = provide(RetryFailedSavesCommandHandler)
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
        return {name: factory.create(name) for name in settings.markets}


def create_container() -> AsyncContainer:
    return make_async_container(ScraperProvider(), ScrapingProvider())
