# pyright: strict
from pydantic import BaseModel

from application.raw_market_observations import MarketProductObservation


class RawProductObservation(BaseModel):
    name: str
    price_text: str
    category: str
    subcategory: str
    quantity_text: str | None = None
    image_url: str

    @staticmethod
    def from_observation(
        observation: MarketProductObservation,
    ) -> RawProductObservation:
        product = observation.product
        return RawProductObservation(
            name=product.name,
            price_text=product.price,
            image_url=product.image_url,
            quantity_text=product.quantity,
            category=observation.category,
            subcategory=observation.subcategory,
        )
