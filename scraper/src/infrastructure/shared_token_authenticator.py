# pyright: strict
import secrets

from application.abstractions import SecretVault
from application.authentication import (
    AuthenticationNotConfiguredError,
    TokenAuthenticator,
)
from infrastructure.secrets import SecretNotFoundError


class SharedTokenAuthenticator(TokenAuthenticator):
    def __init__(self, secret_vault: SecretVault, token_secret_name: str) -> None:
        self.__secret_vault = secret_vault
        self.__token_secret_name = token_secret_name

    def authenticate(self, token: str | None) -> bool:
        try:
            expected_token = self.__secret_vault.read_secret(self.__token_secret_name)
        except SecretNotFoundError as error:
            raise AuthenticationNotConfiguredError(
                "Scraper API authentication is not configured"
            ) from error

        if not expected_token:
            raise AuthenticationNotConfiguredError(
                "Scraper API authentication is not configured"
            )

        return token is not None and secrets.compare_digest(
            token.encode(), expected_token.encode()
        )
