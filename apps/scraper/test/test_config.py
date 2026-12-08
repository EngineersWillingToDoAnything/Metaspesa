import pytest
from pydantic import ValidationError

from config import load_config


def write_config(config_file, content: str) -> None:
    config_file.write_text(content.strip(), encoding="utf-8")


def valid_config_yaml() -> str:
    return """
scrapers:
  skipped_categories:
    - "Category"
"""


@pytest.mark.parametrize(
    ("field_path", "expected"),
    [
        ("scrapers.skipped_categories", ["Category"]),
    ],
)
def test_loads_valid_config_value(tmp_path, field_path: str, expected):
    # Arrange
    config_file = tmp_path / "config.yaml"
    write_config(config_file, valid_config_yaml())

    # Act
    config = load_config(config_file)
    value = config
    for attribute in field_path.split("."):
        value = getattr(value, attribute)

    # Assert
    assert value == expected


def test_raises_if_config_path_is_invalid(tmp_path):
    # Arrange
    missing_config_file = tmp_path / "missing.yaml"

    # Act / Assert
    with pytest.raises(FileNotFoundError):
        load_config(missing_config_file)


def test_raises_if_config_is_empty(tmp_path):
    # Arrange
    config_file = tmp_path / "config.yaml"
    config_file.write_text("", encoding="utf-8")

    # Act / Assert
    with pytest.raises(ValidationError):
        load_config(config_file)
