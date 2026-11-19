# pyright: strict
import asyncio
from contextlib import aclosing
from unittest.mock import call, create_autospec

import pytest

from application.abstractions import MarketWebScraper
from application.raw_market_observations import (
    MarketProductObservation,
    MarketScrapeCompleted,
    MarketScrapeEvent,
)
from application.use_cases import (
    MarketNotConfiguredError,
    ScrapeMarketObservationsQueryHandler,
)
from domain import Product, Subcategory


async def test_collects_products_with_category_and_subcategory_context():
    # Arrange
    market_name = "Frutería Manolo"
    postal_code = "38320"
    milk = Product("Leche, 1 L", "Leche", 1.25, "1 L", "https://shop.example/milk.jpg")
    bread = Product("Pan, 500 g", "Pan", 2.0, "500 g", "https://shop.example/bread.jpg")
    dairy = Subcategory("Leche", "https://shop.example/dairy")
    bakery = Subcategory("Pan", "https://shop.example/bakery")
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos", "Panadería"]
    scraper.get_subcategories.side_effect = [[dairy], [bakery]]
    scraper.scrape_subcategory.side_effect = [[milk], [bread]]
    handler = ScrapeMarketObservationsQueryHandler({market_name: scraper})

    # Act
    events = [event async for event in handler.handle(market_name, postal_code)]

    # Assert
    assert events == [
        MarketProductObservation(milk, "Lácteos", dairy.name),
        MarketProductObservation(bread, "Panadería", bakery.name),
        MarketScrapeCompleted(observation_count=2, category_count=2),
    ]


async def test_uses_requested_postal_code():
    # Arrange
    postal_code = "38320"
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = []
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    async for _event in handler.handle("Alcampo", postal_code):
        pass

    # Assert
    scraper.set_location.assert_awaited_once_with(postal_code)


async def test_preserves_repeated_observations_across_subcategories():
    # Arrange
    product = Product(
        "  Leche  ", "  Leche  ", 1.25, "6 x 1 L", "https://shop.example/milk"
    )
    regular = Subcategory("Leche", "https://shop.example/milk")
    multipacks = Subcategory("Packs", "https://shop.example/packs")
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos"]
    scraper.get_subcategories.return_value = [regular, multipacks]
    scraper.scrape_subcategory.return_value = [product]
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    events = [event async for event in handler.handle("Alcampo", "38320")]

    # Assert
    assert [
        (item.product.name, item.subcategory)
        for item in events
        if isinstance(item, MarketProductObservation)
    ] == [
        ("  Leche  ", regular.name),
        ("  Leche  ", multipacks.name),
    ]


async def test_empty_catalogue_returns_no_observations():
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = []
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    events = [event async for event in handler.handle("Alcampo", "38320")]

    # Assert
    assert events == [MarketScrapeCompleted(observation_count=0, category_count=0)]


@pytest.mark.parametrize(
    "failure", [RuntimeError("Category extraction failed"), asyncio.CancelledError()]
)
async def test_later_subcategory_failure_or_cancellation_never_emits_completion(
    failure: BaseException,
):
    # Arrange
    first = Subcategory("Leche", "https://shop.example/milk")
    later = Subcategory("Yogures", "https://shop.example/yogurt")
    product = Product("Leche", "Leche", 1.25, "1 L", "https://shop.example/milk.jpg")
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos"]
    scraper.get_subcategories.return_value = [first, later]
    scraper.scrape_subcategory.side_effect = [[product], failure]
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    events: list[MarketScrapeEvent] = []
    with pytest.raises(type(failure)):
        async for event in handler.handle("Alcampo", "38320"):
            events.append(event)

    # Assert
    assert events == [MarketProductObservation(product, "Lácteos", first.name)]


async def test_does_not_invoke_scrapers_for_other_markets():
    # Arrange
    market_name = "Mercadona"
    selected = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    selected.get_categories.return_value = []
    other = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    other_name = "Alcampo"
    handler = ScrapeMarketObservationsQueryHandler(
        {market_name: selected, other_name: other}
    )

    # Act
    async for _event in handler.handle(market_name, "38320"):
        pass

    # Assert
    assert other.mock_calls == []


@pytest.mark.parametrize("market_name", ["Unknown", "", "alcampo"])
def test_unknown_market_is_rejected_before_streaming(market_name: str):
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act / Assert
    with pytest.raises(MarketNotConfiguredError, match="Market is not configured"):
        handler.handle(market_name, "38320")


async def test_yields_first_subcategory_before_extracting_the_next():
    # Arrange
    first = Subcategory("Leche", "https://shop.example/milk")
    later = Subcategory("Yogures", "https://shop.example/yogurt")
    product = Product("Leche", "Leche", 1.25, "1 L", "https://shop.example/milk.jpg")
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos"]
    scraper.get_subcategories.return_value = [first, later]
    scraper.scrape_subcategory.return_value = [product]
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    async with aclosing(handler.handle("Alcampo", "38320")) as events:
        await anext(events)

    # Assert
    assert scraper.scrape_subcategory.await_args_list == [call(first)]


async def test_counts_successful_categories_even_when_they_have_no_products():
    # Arrange
    scraper = create_autospec(MarketWebScraper, instance=True, spec_set=True)
    scraper.get_categories.return_value = ["Lácteos", "Panadería"]
    scraper.get_subcategories.return_value = []
    handler = ScrapeMarketObservationsQueryHandler({"Alcampo": scraper})

    # Act
    events = [event async for event in handler.handle("Alcampo", "38320")]

    # Assert
    assert events == [MarketScrapeCompleted(observation_count=0, category_count=2)]
