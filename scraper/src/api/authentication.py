# pyright: strict
from typing import Annotated

from fastapi import Depends, HTTPException
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer

from application.authentication import (
    AuthenticationNotConfiguredError,
    TokenAuthenticator,
)
from dependency_injection import create_token_authenticator

bearer = HTTPBearer(auto_error=False)


def authenticate(
    credentials: Annotated[HTTPAuthorizationCredentials | None, Depends(bearer)],
    authenticator: Annotated[TokenAuthenticator, Depends(create_token_authenticator)],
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
