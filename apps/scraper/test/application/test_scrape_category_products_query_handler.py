# pyright: strict
from unittest.mock import create_autospec

import pytest

from application.abstractions import MarketWebScraper
from application.raw_market_observations import MarketProductObservation
from application.use_cases import (
    CategoryNotFoundError,
    MarketNotConfiguredError,
    ScrapeCategoryProductsQueryHandler,
)
from domain import Product, Subcategory


async def test_returns_selected_category_products_with_subcategory_context():
    # Arrange
    category = "Fruta / Verdura"
    apples = Subcategory("Manzanas", "https://shop.example/apples")
    pears = Subcategory("Peras", "https://shop.example/pears")
    apple = Product("Manzana", "Manzana", "1.25", "1 kg", "https://shop.example/apple")
    pear = Product("Pera", "Pera", "2.0", "1 kg", "https://shop.example/pear")
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos", category, "Panadería"]
    scraper.get_subcategories.return_value = [apples, pears]
    scraper.scrape_subcategory.side_effect = [[apple], [pear]]
    handler = ScrapeCategoryProductsQueryHandler({"Frutería Manolo": scraper})

    # Act
    result = await handler.handle("Frutería Manolo", "38320", category)

    # Assert
    assert result == [
        MarketProductObservation(apple, category, apples.name),
        MarketProductObservation(pear, category, pears.name),
    ]


async def test_unknown_market_is_rejected():
    # Arrange
    handler = ScrapeCategoryProductsQueryHandler({})

    # Act / Assert
    with pytest.raises(MarketNotConfiguredError):
        await handler.handle("Unknown", "38320", "Lácteos")


@pytest.mark.parametrize("category", ["Unknown", "lácteos", ""])
async def test_unknown_category_is_rejected(category: str):
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos"]
    handler = ScrapeCategoryProductsQueryHandler({"Alcampo": scraper})

    # Act / Assert
    with pytest.raises(CategoryNotFoundError):
        await handler.handle("Alcampo", "38320", category)


@pytest.mark.parametrize("has_subcategory", [False, True])
async def test_empty_category_returns_an_empty_list(has_subcategory: bool):
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos"]
    scraper.get_subcategories.return_value = (
        [Subcategory("Leche", "https://shop.example/milk")] if has_subcategory else []
    )
    scraper.scrape_subcategory.return_value = []
    handler = ScrapeCategoryProductsQueryHandler({"Alcampo": scraper})

    # Act
    result = await handler.handle("Alcampo", "38320", "Lácteos")

    # Assert
    assert result == []
