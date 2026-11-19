# Scraper API (#218)

The authenticated GET endpoint runs `ScrapeMarketObservationsQueryHandler` for one
configured market. It yields the existing retailer adapters' products as typed
events, which the API maps incrementally to NDJSON. It does not invoke product
processors, deduplicate, or save products. The existing batch worker and default
Docker entry point remain available with their original processing and persistence
behavior.

## Run locally

Run these commands from `scraper/`, using Python from `.python-version` and a
current version of uv.

PowerShell:

```powershell
uv sync --frozen
uv run playwright install firefox
$env:SCRAPER_API_TOKEN = 'local-development-token'
uv run uvicorn api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Bash:

```bash
uv sync --frozen
uv run playwright install firefox
export SCRAPER_API_TOKEN='local-development-token'
uv run uvicorn api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Use one worker per API instance. To run the existing batch worker instead:

```sh
uv run python src/main.py
```

## Call the endpoint

From a second PowerShell terminal:

```powershell
curl.exe -N -i "http://localhost:8000/api/v1/markets/Alcampo/observations?postal_code=38320" -H "Authorization: Bearer local-development-token"
```

The request has no body. `market_name` identifies the retailer; the existing
extractors support `Alcampo` and `Mercadona`. `postal_code` is required and must be
nonempty. The market must be listed in `config.yaml`. Run from `scraper/` so the
configuration file can be found.

The request returns HTTP 200 with `Content-Type: application/x-ndjson` and streams
product records as each subcategory finishes. The existing retailer adapters
return a list per subcategory, so records within a subcategory still wait for that
subcategory's extraction to finish. The use case and mapper do not buffer the
whole market. A full scrape can take 7–20 minutes; `curl.exe -N` disables client
output buffering so records are displayed as they arrive.

Each request creates one browser driver, selects the requested retailer, and
keeps it open for the response stream, then closes it on completion, failure,
disconnect, or cancellation. The API does not create the old batch use case or an
HTTP client for saving products to the server.
The injected handler receives a map of configured market scrapers. The endpoint
explicitly calls `handler.handle(market_name, postal_code)`; the use case selects
the scraper and rejects unknown markets, which the API maps to HTTP 404.
This call validates the market immediately and returns an async generator; it is
not awaited. The generator yields `MarketProductObservation` records, then exactly
one `MarketScrapeCompleted` record after all categories finish. The mapper converts
each event to one NDJSON line, retaining the completion counts from the use case.

## Authentication and errors

The current implementation uses a shared bearer token; there is no login endpoint
or token issuer. Configure the same token on the scraper and its caller. The
`local-development-token` value above is only a local example.

`LocalSecretVault` reads `/run/secrets/scraper_api_token` first, falling back to
`SCRAPER_API_TOKEN` when the file does not exist. Missing or empty configuration
disables access. Kubernetes workload authentication has not been implemented.

The HTTP adapter receives a `TokenAuthenticator` through FastAPI dependency
injection. `create_token_authenticator()` in `src/dependency_injection.py` wires a
`SharedTokenAuthenticator` with a `LocalSecretVault`.

| Status | Trigger |
| --- | --- |
| 401 | Missing or rejected bearer token when authentication is configured. Includes `WWW-Authenticate: Bearer`. |
| 404 | Unknown API route or a market not listed in `config.yaml`. |
| 405 | Wrong HTTP method, such as POST to the observations endpoint. |
| 422 | Missing or empty `postal_code`; the response includes a structured `errors` array. |
| 500 | Unexpected exception; the response hides its message and stack trace. |
| 501 | An invoked operation raises `NotImplementedError`. |
| 503 | The scraper's API token is missing or empty. |

Errors before streaming starts use `application/problem+json` through
`fastapi-problem-details`. Once response headers have been sent, extraction failures
abort the stream without `completed`; they cannot become a new HTTP error response.
Custom handlers map unknown markets to 404, map `NotImplementedError` to 501, and
sanitize unexpected 500 errors.

## Run the API in Docker

From `scraper/`, with the environment variable set as above:

```sh
docker build -t metaspesa-scraper .
docker run --rm -p 8000:8000 -e SCRAPER_API_TOKEN --entrypoint uvicorn metaspesa-scraper api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Without the entry-point override, the image runs the existing batch worker.

## NDJSON response

Each line is a JSON event. Example shape; actual values come from the retailer:

```ndjson
{"type":"product","observation":{"name":"Leche entera","price_text":"1.25","category":"Lácteos","subcategory":"Leche","quantity_text":"1 L","image_url":"https://retailer.example/leche.jpg","brand":null}}
{"type":"completed","observation_count":1,"category_count":1}
```

Required observation fields: `name`, `price_text`, `category`, `subcategory`, and
`image_url`. `quantity_text` and `brand` may be null or omitted. Category labels and
names and quantity strings pass through without application processing. The
existing retailer adapters already parse prices as floats, so `price_text` is
currently their numeric value converted to a string, not the original price label.
Any numeric quantities are also converted to strings. Preserving original price
labels requires a later adapter change. The contract contains no product ID.

A completed event is required for success. Once streaming starts, a failure
cannot replace the response with Problem Details; EOF without `completed` means
the scrape is incomplete. Failure or cancellation never creates a completion
record. The client must consume the stream incrementally and verify that the final
completion record is present.

## OpenAPI and verification

With the API running, open http://localhost:8000/docs for interactive docs or
http://localhost:8000/openapi.json for the live contract.

After changing routes or schemas, regenerate `openapi/v1.json`:

```sh
uv run python src/export_openapi.py
uv run python src/export_openapi.py --check
```

Run the focused adapter/handler unit tests and static checks from `scraper/`:

```sh
uv run pytest test/api
uv run ruff check src test
uv run ruff format --check src test
uv run pyright src test
```

The API tests cover authentication, error mapping, record serialization, and ASGI
stream delivery and cleanup. They do not start an HTTP server, open browsers, or
read real secrets. Run the extraction use-case tests with:

```sh
uv run pytest test/application/test_scrape_market_observations_query_handler.py
```
