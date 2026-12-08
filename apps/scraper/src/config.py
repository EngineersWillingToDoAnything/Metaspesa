from pathlib import Path

import yaml
from pydantic import BaseModel


class ScraperSettings(BaseModel):
    skipped_categories: list[str]


class AppConfig(BaseModel):
    scrapers: ScraperSettings


def load_config(config_path: str | Path = "config.yaml") -> AppConfig:
    with open(config_path, encoding="utf-8") as file:
        raw_data = yaml.safe_load(file) or {}
    return AppConfig(**raw_data)
