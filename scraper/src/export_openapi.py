"""Export the API contract, or check the committed artifact for drift."""

import argparse
import json
from pathlib import Path

from api.app import create_app

CONTRACT_PATH = Path(__file__).resolve().parents[1] / "openapi" / "v1.json"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    document = json.dumps(create_app().openapi(), indent=2, ensure_ascii=False) + "\n"

    if args.check:
        if not CONTRACT_PATH.exists() or CONTRACT_PATH.read_text("utf-8") != document:
            parser.exit(
                1, "OpenAPI is out of date: run uv run python src/export_openapi.py\n"
            )
    else:
        CONTRACT_PATH.parent.mkdir(parents=True, exist_ok=True)
        CONTRACT_PATH.write_text(document, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
