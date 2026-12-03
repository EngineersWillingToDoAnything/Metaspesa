# pyright: strict
from dataclasses import dataclass

from domain import Product


@dataclass(frozen=True)
class MarketProductObservation:
    product: Product
    category: str
    subcategory: str
