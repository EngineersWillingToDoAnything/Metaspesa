# pyright: strict
from typing import Annotated

from fastapi import APIRouter, Depends, Query

from api.authentication import authenticate
from api.dependencies import get_market_observations_handler
from api.market_observations_response_mapper import MarketObservationsResponseMapper
from api.ndjson_streaming_response import NDJSONStreamingResponse
from application.use_cases import ScrapeMarketObservationsQueryHandler

router = APIRouter(prefix="/api/v1/markets", dependencies=[Depends(authenticate)])


@router.get(
    "/{market_name}/observations",
    operation_id="scrape_market_observations",
    response_class=NDJSONStreamingResponse,
    status_code=200,
    responses={
        200: {
            "description": (
                "Product events are streamed as each subcategory finishes. "
                "A completed event is emitted only after the market scrape succeeds."
            ),
            "content": {
                "application/x-ndjson": {
                    "schema": {"type": "string"},
                    "x-ndjson-event-schema": {
                        "oneOf": [
                            {"$ref": "#/components/schemas/ProductEvent"},
                            {"$ref": "#/components/schemas/CompletedEvent"},
                        ],
                        "discriminator": {"propertyName": "type"},
                    },
                }
            },
        },
    },
)
async def scrape_market(
    market_name: str,
    postal_code: Annotated[str, Query(min_length=1)],
    handler: Annotated[
        ScrapeMarketObservationsQueryHandler,
        Depends(get_market_observations_handler, scope="request"),
    ],
    mapper: Annotated[
        MarketObservationsResponseMapper, Depends(MarketObservationsResponseMapper)
    ],
) -> NDJSONStreamingResponse:
    events = handler.handle(market_name, postal_code)
    return NDJSONStreamingResponse(mapper.to_ndjson(events))
