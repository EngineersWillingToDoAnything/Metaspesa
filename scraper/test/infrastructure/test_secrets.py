import pytest

from infrastructure.secrets import LocalSecretVault, SecretNotFoundError


def test_reads_secret_from_environment(monkeypatch):
    # Arrange
    monkeypatch.setenv("SCRAPER_API_TOKEN", "test-token")
    vault = LocalSecretVault()

    # Act
    secret = vault.read_secret("scraper_api_token")

    # Assert
    assert secret == "test-token"


def test_missing_secret_error_contains_secret_name(monkeypatch):
    # Arrange
    monkeypatch.delenv("METASPESA_MISSING_SECRET", raising=False)
    vault = LocalSecretVault()

    # Act / Assert
    with pytest.raises(SecretNotFoundError) as ex:
        vault.read_secret("metaspesa_missing_secret")

    assert "metaspesa_missing_secret" in str(ex.value)


def test_missing_secret_error_contains_environment_variable_name(monkeypatch):
    # Arrange
    monkeypatch.delenv("METASPESA_MISSING_SECRET", raising=False)
    vault = LocalSecretVault()

    # Act / Assert
    with pytest.raises(SecretNotFoundError) as ex:
        vault.read_secret("metaspesa_missing_secret")

    assert "METASPESA_MISSING_SECRET" in str(ex.value)
