FROM python:3.15.2-slim AS builder

COPY --from=ghcr.io/astral-sh/uv:latest /uv /uvx /bin/

WORKDIR /app

COPY pyproject.toml uv.lock ./

RUN apt-get update \
    && apt-get install -y --no-install-recommends build-essential \
    && rm -rf /var/lib/apt/lists/*

RUN uv sync --frozen --no-dev --no-install-project

FROM python:3.15.2-slim

WORKDIR /app

COPY --from=builder /app/.venv /app/.venv

ENV PATH="/app/.venv/bin:$PATH"

RUN apt-get update \
    && apt-get install -y --no-install-recommends libatomic1 \
    && playwright install --with-deps firefox \
    && rm -rf /var/lib/apt/lists/*

COPY . .

EXPOSE 8000

ENTRYPOINT [ "uvicorn", "api.app:app", "--app-dir", "src", "--host", "0.0.0.0", "--port", "8000", "--workers", "1" ]