from abc import ABC, abstractmethod

from domain import Product, Subcategory


class SecretVault(ABC):
    @abstractmethod
    def read_secret(self, name: str) -> str: ...


class MarketWebScraper(ABC):
    @abstractmethod
    async def set_location(self, postal_code: str) -> None: ...

    @abstractmethod
    async def get_categories(self) -> list[str]: ...

    @abstractmethod
    async def get_subcategories(self, category: str) -> list[Subcategory]: ...

    @abstractmethod
    async def scrape_subcategory(self, subcategory: Subcategory) -> list[Product]: ...
