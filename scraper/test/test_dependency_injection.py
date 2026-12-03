from unittest.mock import AsyncMock, create_autospec

import httpx
import pytest
from fastapi.testclient import TestClient

from api.app import create_app
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    RetryFailedSavesCommandHandler,
    ScrapeCategoryProductsQueryHandler,
    ScrapeMarketsCommandHandler,
)
from dependency_injection import create_container
from infrastructure.playwright_driver import PlaywrightDriver
from infrastructure.web_driver import WebDriver


@pytest.mark.parametrize("fail", [False, True])
async def test_scraping_scope_closes_browser_on_success_and_failure(monkeypatch, fail):
    # Arrange
    driver = create_autospec(WebDriver, instance=True)
    monkeypatch.setattr(PlaywrightDriver, "create", AsyncMock(return_value=driver))
    container = create_container()

    # Act
    try:
        try:
            async with container() as scope:
                await scope.get(GetMarketCategoriesQueryHandler)
                await scope.get(ScrapeCategoryProductsQueryHandler)
                await scope.get(ScrapeMarketsCommandHandler)
                await scope.get(RetryFailedSavesCommandHandler)
                if fail:
                    raise RuntimeError("Scraping failed")
        except RuntimeError:
            if not fail:
                raise
    finally:
        await container.close()

    # Assert
    driver.quit.assert_awaited_once()


async def test_container_closes_http_client():
    # Arrange
    container = create_container()
    client = await container.get(httpx.AsyncClient)

    # Act
    await container.close()

    # Assert
    assert client.is_closed


def test_api_authenticates_without_opening_browser(monkeypatch):
    # Arrange
    monkeypatch.setenv("SCRAPER_API_TOKEN", "test-token")
    create_driver = AsyncMock()
    monkeypatch.setattr(PlaywrightDriver, "create", create_driver)

    # Act
    with TestClient(create_app()) as client:
        response = client.get("/api/v1/markets/Alcampo/categories?postal_code=38320")

    # Assert
    assert (response.status_code, create_driver.await_count) == (401, 0)


async def test_separate_scraping_scopes_use_separate_browsers(monkeypatch):
    # Arrange
    drivers = [create_autospec(WebDriver, instance=True) for _ in range(2)]
    monkeypatch.setattr(PlaywrightDriver, "create", AsyncMock(side_effect=drivers))
    container = create_container()

    # Act
    try:
        async with container() as first:
            first_driver = await first.get(WebDriver)
            async with container() as second:
                second_driver = await second.get(WebDriver)
    finally:
        await container.close()

    # Assert
    assert first_driver is not second_driver
