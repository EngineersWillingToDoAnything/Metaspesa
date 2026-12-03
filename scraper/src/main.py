import asyncio
import logging
import os

from application.use_cases import (
    RetryFailedSavesCommandHandler,
    ScrapeMarketsCommandHandler,
)
from config import AppConfig
from dependency_injection import create_container
from infrastructure.telemetry.otel import setup_telemetry
from infrastructure.telemetry.scraper_telemetry import ScraperTelemetry


async def main() -> None:
    logging.basicConfig(
        level=logging.getLevelName(os.getenv("LOG_LEVEL", "INFO")),  # pyright: ignore[reportDeprecated]
        format="\033[1m%(asctime)s\033[0m - \033[1m%(levelname)s\033[0m: %(name)s\n\t%(message)s",  # noqa: E501
    )

    telemetry = setup_telemetry(os.getenv("OTEL_EXPORTER_OTLP_ENDPOINT"))

    container = create_container()
    try:
        async with container() as scope:
            settings = await scope.get(AppConfig)
            scrape_handler = await scope.get(ScrapeMarketsCommandHandler)
            retry_handler = await scope.get(RetryFailedSavesCommandHandler)
            await asyncio.gather(
                retry_failed_saves(telemetry, retry_handler),
                scrape(telemetry, scrape_handler, settings.postal_code),
            )
    finally:
        await container.close()


async def retry_failed_saves(
    telemetry: ScraperTelemetry, retry_handler: RetryFailedSavesCommandHandler
) -> None:
    with telemetry.measure_run("retry_failed_saves"):
        await retry_handler.handle()


async def scrape(
    telemetry: ScraperTelemetry,
    scrape_handler: ScrapeMarketsCommandHandler,
    postal_code: str,
) -> None:
    with telemetry.measure_run("scrape_all_markets"):
        await scrape_handler.handle(postal_code)


if __name__ == "__main__":
    asyncio.run(main())
