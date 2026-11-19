# pyright: strict
from typing import Annotated

from fastapi import APIRouter, Depends, Query
from fastapi.responses import StreamingResponse

from api.authentication import authenticate

router = APIRouter(prefix="/api/v1/markets", dependencies=[Depends(authenticate)])


@router.get(
    "/{market_name}/observations",
    operation_id="scrape_market_observations",
    response_class=StreamingResponse,
    responses={
        200: {
            "description": (
                "One JSON event per line. A successful scrape ends with exactly "
                "one completed event. EOF without completed means incomplete."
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
    market_name: str, postal_code: Annotated[str, Query(min_length=1)]
) -> StreamingResponse:
    raise NotImplementedError("Raw market extraction is not implemented yet")
