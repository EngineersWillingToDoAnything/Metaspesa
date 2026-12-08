from dataclasses import dataclass


@dataclass
class Product:
    raw_content: str
    name: str
    price: str
    quantity: str
    image_url: str
    brand: str | None = None
    unit_of_measure: str = ""

    def __eq__(self, value: object) -> bool:
        if not isinstance(value, Product):
            return False

        return (
            self.name == value.name
            and self.price == value.price
            and self.quantity == value.quantity
            and self.unit_of_measure == value.unit_of_measure
            and self.brand == value.brand
        )

    def __ne__(self, value: object) -> bool:
        return not self.__eq__(value)

    def __hash__(self) -> int:
        return hash(
            (self.name, self.price, self.quantity, self.unit_of_measure, self.brand)
        )


@dataclass
class Subcategory:
    name: str
    url: str
