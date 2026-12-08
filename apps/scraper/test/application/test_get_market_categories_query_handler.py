# pyright: strict
from unittest.mock import create_autospec

import pytest

from application.abstractions import MarketWebScraper
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    MarketNotConfiguredError,
)


@pytest.mark.parametrize(
    "categories", [[], ["Lácteos"], ["Lácteos", "Fruta / Verdura"]]
)
async def test_returns_retailer_categories_without_changing_labels(
    categories: list[str],
):
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = categories
    handler = GetMarketCategoriesQueryHandler({"Frutería Manolo": scraper})

    # Act
    result = await handler.handle("Frutería Manolo", "38320")

    # Assert
    assert result == categories


async def test_unknown_market_is_rejected():
    # Arrange
    handler = GetMarketCategoriesQueryHandler({})

    # Act / Assert
    with pytest.raises(MarketNotConfiguredError):
        await handler.handle("Unknown", "38320")
