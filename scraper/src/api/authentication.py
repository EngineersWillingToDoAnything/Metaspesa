# pyright: strict
from typing import Annotated

from dishka.integrations.fastapi import FromDishka, inject
from fastapi import Depends, HTTPException
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer

from application.authentication import (
    AuthenticationNotConfiguredError,
    TokenAuthenticator,
)

bearer = HTTPBearer(auto_error=False)


@inject
def authenticate(
    credentials: Annotated[HTTPAuthorizationCredentials | None, Depends(bearer)],
    authenticator: FromDishka[TokenAuthenticator],
) -> None:
    try:
        authenticated = authenticator.authenticate(
            credentials.credentials if credentials else None
        )
    except AuthenticationNotConfiguredError as error:
        raise HTTPException(
            503, "Scraper API authentication is not configured"
        ) from error

    if not authenticated:
        raise HTTPException(
            401, "Invalid bearer token", headers={"WWW-Authenticate": "Bearer"}
        )
