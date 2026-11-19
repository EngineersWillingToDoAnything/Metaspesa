# pyright: strict
from collections.abc import AsyncGenerator
from contextlib import aclosing

from api.schemas import CompletedEvent, ProductEvent, RawProductObservation
from application.raw_market_observations import (
    MarketProductObservation,
    MarketScrapeEvent,
)


class MarketObservationsResponseMapper:
    async def to_ndjson(
        self, events: AsyncGenerator[MarketScrapeEvent]
    ) -> AsyncGenerator[str]:
        async with aclosing(events):
            async for event in events:
                if isinstance(event, MarketProductObservation):
                    product = event.product
                    response = ProductEvent(
                        observation=RawProductObservation(
                            name=product.name,
                            # The existing adapters have already parsed these values.
                            price_text=str(product.price),
                            category=event.category,
                            subcategory=event.subcategory,
                            image_url=product.image_url,
                            quantity_text=str(product.quantity),
                            brand=product.brand,
                        )
                    )
                else:
                    response = CompletedEvent(
                        observation_count=event.observation_count,
                        category_count=event.category_count,
                    )
                yield response.model_dump_json() + "\n"
