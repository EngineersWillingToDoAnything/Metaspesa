# pyright: strict
from unittest.mock import create_autospec

import pytest
from fastapi import HTTPException
from fastapi.security import HTTPAuthorizationCredentials

from api.authentication import authenticate
from application.authentication import (
    AuthenticationNotConfiguredError,
    TokenAuthenticator,
)


@pytest.mark.parametrize("token", ["accepted-token", "töken", ""])
def test_passes_bearer_token_unchanged_to_authenticator(token: str):
    # Arrange
    credentials = HTTPAuthorizationCredentials(scheme="Bearer", credentials=token)
    authenticator = create_autospec(TokenAuthenticator, instance=True, spec_set=True)
    authenticator.authenticate.return_value = True

    # Act
    authenticate(credentials, authenticator)

    # Assert
    authenticator.authenticate.assert_called_once_with(token)


def test_delegates_missing_credentials_to_authenticator():
    # Arrange
    authenticator = create_autospec(TokenAuthenticator, instance=True, spec_set=True)
    authenticator.authenticate.return_value = False

    # Act
    with pytest.raises(HTTPException):
        authenticate(None, authenticator)

    # Assert
    authenticator.authenticate.assert_called_once_with(None)


@pytest.mark.parametrize("token", [None, "rejected-token", ""])
def test_rejected_credentials_raise_unauthorized_with_bearer_challenge(
    token: str | None,
):
    # Arrange
    credentials = (
        HTTPAuthorizationCredentials(scheme="Bearer", credentials=token)
        if token is not None
        else None
    )
    authenticator = create_autospec(TokenAuthenticator, instance=True, spec_set=True)
    authenticator.authenticate.return_value = False

    # Act
    with pytest.raises(HTTPException) as error:
        authenticate(credentials, authenticator)

    # Assert
    assert (error.value.status_code, error.value.detail, error.value.headers) == (
        401,
        "Invalid bearer token",
        {"WWW-Authenticate": "Bearer"},
    )


def test_unconfigured_authentication_returns_503_without_private_details():
    # Arrange
    credentials = HTTPAuthorizationCredentials(scheme="Bearer", credentials="token")
    authenticator = create_autospec(TokenAuthenticator, instance=True, spec_set=True)
    authenticator.authenticate.side_effect = AuthenticationNotConfiguredError(
        "Private configuration path /internal/secrets"
    )

    # Act
    with pytest.raises(HTTPException) as error:
        authenticate(credentials, authenticator)

    # Assert
    assert (error.value.status_code, error.value.detail) == (
        503,
        "Scraper API authentication is not configured",
    )


def test_unexpected_authentication_failure_propagates_to_server_error_handler():
    # Arrange
    credentials = HTTPAuthorizationCredentials(scheme="Bearer", credentials="token")
    authenticator = create_autospec(TokenAuthenticator, instance=True, spec_set=True)
    failure = RuntimeError("Authentication provider is unavailable")
    authenticator.authenticate.side_effect = failure

    # Act
    with pytest.raises(RuntimeError) as error:
        authenticate(credentials, authenticator)

    # Assert
    assert error.value is failure
