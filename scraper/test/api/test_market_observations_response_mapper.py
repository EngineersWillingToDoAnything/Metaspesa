# pyright: strict
import json
from collections.abc import AsyncGenerator
from contextlib import aclosing

import pytest

from api.market_observations_response_mapper import MarketObservationsResponseMapper
from application.raw_market_observations import (
    MarketProductObservation,
    MarketScrapeCompleted,
    MarketScrapeEvent,
)
from domain import Product


async def event_stream(
    *events: MarketScrapeEvent,
) -> AsyncGenerator[MarketScrapeEvent]:
    for event in events:
        yield event


async def test_maps_product_values_and_context_followed_by_completion():
    # Arrange
    product = Product(
        raw_content="  Leche entera  , 6 x 1 L",
        name="  Leche entera  ",
        price=1.25,
        quantity="6 x 1 L",
        image_url="https://shop.example/milk.jpg",
    )
    events = event_stream(
        MarketProductObservation(product, "Lácteos", "Leche"),
        MarketScrapeCompleted(observation_count=1, category_count=2),
    )
    mapper = MarketObservationsResponseMapper()

    # Act
    lines = [line async for line in mapper.to_ndjson(events)]

    # Assert
    assert [json.loads(line) for line in lines] == [
        {
            "type": "product",
            "observation": {
                "name": product.name,
                "price_text": "1.25",
                "quantity_text": product.quantity,
                "category": "Lácteos",
                "subcategory": "Leche",
                "image_url": product.image_url,
                "brand": None,
            },
        },
        {"type": "completed", "observation_count": 1, "category_count": 2},
    ]


async def test_maps_empty_catalogue_completion():
    # Arrange
    events = event_stream(MarketScrapeCompleted(observation_count=0, category_count=0))
    mapper = MarketObservationsResponseMapper()

    # Act
    lines = [line async for line in mapper.to_ndjson(events)]

    # Assert
    assert [json.loads(line) for line in lines] == [
        {"type": "completed", "observation_count": 0, "category_count": 0}
    ]


async def test_escapes_embedded_newlines_so_each_record_stays_on_one_line():
    # Arrange
    product = Product(
        "Leche", "Leche\nentera", 1.25, "1 L", "https://shop.example/milk"
    )
    events = event_stream(
        MarketProductObservation(product, "Lácteos", "Leche"),
        MarketScrapeCompleted(observation_count=1, category_count=1),
    )
    mapper = MarketObservationsResponseMapper()

    # Act
    lines = [line async for line in mapper.to_ndjson(events)]

    # Assert
    assert [line.count("\n") for line in lines] == [1, 1]


async def test_does_not_fabricate_completion_when_source_ends_without_it():
    # Arrange
    product = Product("Leche", "Leche", 1.25, "1 L", "https://shop.example/milk")
    events = event_stream(MarketProductObservation(product, "Lácteos", "Leche"))
    mapper = MarketObservationsResponseMapper()

    # Act
    lines = [line async for line in mapper.to_ndjson(events)]

    # Assert
    assert [json.loads(line)["type"] for line in lines] == ["product"]


async def test_delivers_product_before_later_source_failure():
    # Arrange
    product = Product("Leche", "Leche", 1.25, "1 L", "https://shop.example/milk")

    async def failing_events() -> AsyncGenerator[MarketScrapeEvent]:
        yield MarketProductObservation(product, "Lácteos", "Leche")
        raise RuntimeError("Extraction failed")

    mapper = MarketObservationsResponseMapper()

    # Act
    lines: list[str] = []
    with pytest.raises(RuntimeError, match="Extraction failed"):
        async for line in mapper.to_ndjson(failing_events()):
            lines.append(line)

    # Assert
    assert [json.loads(line)["type"] for line in lines] == ["product"]


async def test_closing_mapper_closes_upstream_extraction():
    # Arrange
    product = Product("Leche", "Leche", 1.25, "1 L", "https://shop.example/milk")
    closed = False

    async def tracked_events() -> AsyncGenerator[MarketScrapeEvent]:
        nonlocal closed
        try:
            yield MarketProductObservation(product, "Lácteos", "Leche")
            yield MarketScrapeCompleted(observation_count=1, category_count=1)
        finally:
            closed = True

    mapper = MarketObservationsResponseMapper()

    # Act
    async with aclosing(mapper.to_ndjson(tracked_events())) as lines:
        await anext(lines)

    # Assert
    assert closed
