# pyright: strict
from dataclasses import dataclass

from domain import Product


@dataclass(frozen=True)
class MarketProductObservation:
    product: Product
    category: str
    subcategory: str


@dataclass(frozen=True)
class MarketScrapeCompleted:
    observation_count: int
    category_count: int


type MarketScrapeEvent = MarketProductObservation | MarketScrapeCompleted
