# pyright: strict
from fastapi import FastAPI

from api.schemas import CompletedEvent, ProductEvent


def register_api_schemas(app: FastAPI) -> None:
    """Register NDJSON line types that StreamingResponse cannot infer."""
    schema = app.openapi()
    schemas = schema.setdefault("components", {}).setdefault("schemas", {})
    for event in (ProductEvent, CompletedEvent):
        event_schema = event.model_json_schema(
            ref_template="#/components/schemas/{model}"
        )
        schemas.update(event_schema.pop("$defs", {}))
        schemas[event.__name__] = event_schema
