# Scraper API

The authenticated GET endpoints list a configured market's categories and extract
products from one selected category. `GetMarketCategoriesQueryHandler` handles
discovery; `ScrapeCategoryProductsQueryHandler` collects the existing retailer
adapters' products for that category, which the API maps to a JSON array.
They do not invoke product processors, deduplicate, or save products.
The existing batch worker and default
Docker entry point remain available with their original processing and persistence
behavior.

Compose runs this API; the server owns processing, persistence, and scheduling.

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

## List categories and extract products

From a second PowerShell terminal:

```powershell
curl.exe -i "http://localhost:8000/api/v1/markets/Alcampo/categories?postal_code=38320" -H "Authorization: Bearer local-development-token"
```

The response is a JSON array of the retailer's category labels, for example:

```json
["Lácteos", "Fruta / Verdura"]
```

Pass one exact label in the category path. Use URL encoding for spaces, accents,
slashes, and other special characters. For example, using a label returned by the
categories endpoint:

```powershell
curl.exe -i "http://localhost:8000/api/v1/markets/Alcampo/categories/Fruta%20%2F%20Verdura/products?postal_code=38320" -H "Authorization: Bearer local-development-token"
```

Both requests have no body. `market_name` identifies the retailer; the existing
extractors support `Alcampo` and `Mercadona`. `postal_code` is required and must be
nonempty. The market must be listed in `config.yaml`. Run from `scraper/` so the
configuration file can be found.

Category matching is case-sensitive. Each request selects the postal code and
discovers categories in a fresh browser session. The product request validates the
category and extracts only its subcategories; other
categories' products are not scraped. A category that is not returned by discovery
produces HTTP 404 Problem Details. There is no session token to carry between calls.

Both endpoints return HTTP 200 with `Content-Type: application/json`. The products
response arrives after all of the selected category's subcategories have finished.
An empty category returns `[]`. The full category is held in memory until the
response is sent; configure client and proxy timeouts to allow category extraction
to finish.

Each request creates one browser driver, selects the requested retailer, and
closes it after the handler and response mapping finish, including on failure or cancellation.
The API does not create the old batch use case or an
HTTP client for saving products to the server.
Both handlers receive a map of configured market scrapers through dependency
injection. The product endpoint awaits
`handler.handle(market_name, postal_code, category_name)` and receives a list of
`MarketProductObservation` records. `RawProductObservation.from_observation()`
creates each HTTP response model;
the application layer has no dependency on FastAPI or its schemas.

## Authentication and errors

The current implementation uses a shared bearer token; there is no login endpoint
or token issuer. Configure the same token on the scraper and its caller. The
`local-development-token` value above is only a local example.

`LocalSecretVault` reads `/run/secrets/scraper_api_token` first, falling back to
`SCRAPER_API_TOKEN` when the file does not exist. Missing or empty configuration
disables access. Kubernetes workload authentication has not been implemented.

The HTTP adapter receives a `TokenAuthenticator` through Dishka's FastAPI
integration. `ScraperProvider` in `src/dependency_injection.py` supplies a
`SharedTokenAuthenticator` with a `LocalSecretVault`. Application-scoped providers
share configuration and repositories; request-scoped providers create handlers
and a fresh browser session. Dishka closes each browser when its scope exits and
the HTTP client when the application container closes. The batch worker uses the
same providers within a single scraping scope.

| Status | Trigger |
| --- | --- |
| 401 | Missing or rejected bearer token when authentication is configured. Includes `WWW-Authenticate: Bearer`. |
| 404 | Unknown route, unconfigured market, or category not found in that market. |
| 405 | Wrong HTTP method, such as POST to the categories endpoint. |
| 422 | Missing or empty `postal_code`; includes a structured `errors` array. |
| 500 | Unexpected exception; the response hides its message and stack trace. |
| 501 | An invoked operation raises `NotImplementedError`. |
| 503 | The scraper's API token is missing or empty. |

Errors use `application/problem+json` through `fastapi-problem-details`.
Custom handlers map unknown markets and categories to 404, map
`NotImplementedError` to 501, and sanitize unexpected 500 errors. Exceptions that
propagate from extraction produce an error response instead of a partial product
array. Existing retailer retry and skip policies remain unchanged.

## Run the API in Docker

From `scraper/`, with the environment variable set as above:

```sh
docker build -t metaspesa-scraper .
docker run --rm -p 8000:8000 -e SCRAPER_API_TOKEN --entrypoint uvicorn metaspesa-scraper api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Without the entry-point override, the image runs the existing batch worker.

## Products response

The response is a JSON array. Example shape; actual values come from the retailer:

```json
[
  {
    "name": "Leche entera",
    "price_text": "1.25",
    "category": "Lácteos",
    "subcategory": "Leche",
    "quantity_text": "1 L",
    "image_url": "https://retailer.example/leche.jpg"
  }
]
```

Required observation fields: `name`, `price_text`, `category`, `subcategory`, and
`image_url`. `quantity_text` may be null or omitted. Brand is extracted by the
server from `name`. Category labels and
names and quantity strings pass through without application processing. The
existing retailer adapters already parse prices as floats, so `price_text` is
currently their numeric value converted to a string, not the original price label.
Any numeric quantities are also converted to strings. Preserving original price
labels requires a later adapter change. The contract contains no product ID.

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

The API unit tests cover authentication, error mapping, and record serialization.
They do not start an HTTP server, open browsers, or read real secrets. Run the
category discovery and extraction use-case tests with:

```sh
uv run pytest test/application/test_get_market_categories_query_handler.py test/application/test_scrape_category_products_query_handler.py
```
