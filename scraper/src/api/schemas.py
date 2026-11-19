# pyright: strict
from typing import Literal

from pydantic import BaseModel


class RawProductObservation(BaseModel):
    name: str
    price_text: str
    category: str
    subcategory: str
    quantity_text: str | None = None
    image_url: str
    brand: str | None = None


class ProductEvent(BaseModel):
    type: Literal["product"] = "product"
    observation: RawProductObservation


class CompletedEvent(BaseModel):
    type: Literal["completed"] = "completed"
    observation_count: int
    category_count: int
