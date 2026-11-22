# pyright: strict
from typing import Annotated

from fastapi import APIRouter, Depends, Query

from api.authentication import authenticate
from api.dependencies import (
    get_category_products_handler,
    get_market_categories_handler,
)
from api.schemas import RawProductObservation
from application.use_cases import (
    GetMarketCategoriesQueryHandler,
    ScrapeCategoryProductsQueryHandler,
)

router = APIRouter(
    prefix="/api/v1/markets/{market_name}/categories",
    dependencies=[Depends(authenticate)],
)


@router.get("", operation_id="get_market_categories")
async def get_categories(
    market_name: str,
    postal_code: Annotated[str, Query(min_length=1)],
    handler: Annotated[
        GetMarketCategoriesQueryHandler, Depends(get_market_categories_handler)
    ],
) -> list[str]:
    return await handler.handle(market_name, postal_code)


@router.get("/{category_name}/products", operation_id="scrape_category_products")
async def scrape_category_products(
    market_name: str,
    category_name: str,
    postal_code: Annotated[str, Query(min_length=1)],
    handler: Annotated[
        ScrapeCategoryProductsQueryHandler,
        Depends(get_category_products_handler),
    ],
) -> list[RawProductObservation]:
    products = await handler.handle(market_name, postal_code, category_name)
    return [RawProductObservation.from_observation(product) for product in products]
