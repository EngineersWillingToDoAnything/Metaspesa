# pyright: strict
import pytest

from api.schemas import RawProductObservation
from application.raw_market_observations import MarketProductObservation
from domain import Product


def test_maps_product_values_and_category_context_without_processing():
    # Arrange
    product = Product(
        raw_content="  Leche entera  , 6 x 1 L",
        name="  Leche entera  ",
        price=" 1,250 € ",
        quantity="6 x 1 L",
        image_url="https://shop.example/milk.jpg",
    )
    observation = MarketProductObservation(product, "Lácteos", "Leche")

    # Act
    result = RawProductObservation.from_observation(observation)

    # Assert
    assert result.model_dump() == {
        "name": product.name,
        "price_text": " 1,250 € ",
        "quantity_text": product.quantity,
        "category": "Lácteos",
        "subcategory": "Leche",
        "image_url": product.image_url,
    }


@pytest.mark.parametrize(
    "quantity", ["  1,5 kg  ", "6 \u00d7 1 L", "Formato\nPaquete\n500 g"]
)
def test_preserves_quantity_labels(quantity: str):
    # Arrange
    product = Product("Leche", "Leche", "1,25 €", quantity, "https://shop.example/milk")
    observation = MarketProductObservation(product, "Lácteos", "Leche")

    # Act
    result = RawProductObservation.from_observation(observation)

    # Assert
    assert result.quantity_text == quantity
