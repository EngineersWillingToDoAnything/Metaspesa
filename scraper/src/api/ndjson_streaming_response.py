# pyright: strict
from collections.abc import AsyncGenerator
from contextlib import aclosing
from typing import override

from fastapi.responses import StreamingResponse
from starlette.types import Receive, Scope, Send


class NDJSONStreamingResponse(StreamingResponse):
    media_type = "application/x-ndjson"

    def __init__(self, content: AsyncGenerator[str]) -> None:
        super().__init__(content, headers={"Cache-Control": "no-store"})
        self.__content = content

    @override
    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        # Starlette does not explicitly close the iterator when sending fails.
        async with aclosing(self.__content):
            await super().__call__(scope, receive, send)
