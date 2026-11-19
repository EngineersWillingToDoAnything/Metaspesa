# pyright: strict
from abc import ABC, abstractmethod


class AuthenticationNotConfiguredError(Exception):
    pass


class TokenAuthenticator(ABC):
    @abstractmethod
    def authenticate(self, token: str | None) -> bool: ...
