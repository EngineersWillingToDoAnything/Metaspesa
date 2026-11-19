# Scraper API (#218)

The API currently exposes an authenticated GET endpoint that raises
`NotImplementedError` and returns HTTP **501**. It does not scrape or stream yet.
The existing batch worker and default Docker entry point remain available.

## Run locally

Run these commands from `scraper/`, using Python from `.python-version` and a
current version of uv.

PowerShell:

```powershell
uv sync --frozen
$env:SCRAPER_API_TOKEN = 'local-development-token'
uv run uvicorn api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Bash:

```bash
uv sync --frozen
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
curl.exe -i "http://localhost:8000/api/v1/markets/Alcampo/observations?postal_code=38320" -H "Authorization: Bearer local-development-token"
```

The request has no body. `market_name` identifies the retailer; the existing
extractors support `Alcampo` and `Mercadona`. `postal_code` is required and must be
nonempty. The stub does not yet validate whether a market is supported.

Expected response:

```http
HTTP/1.1 501 Not Implemented
Content-Type: application/problem+json

{
  "type": "about:blank",
  "title": "Not Implemented",
  "status": 501,
  "detail": "Raw market extraction is not implemented yet",
  "instance": "/api/v1/markets/Alcampo/observations"
}
```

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
| 404 | Unknown API route. |
| 405 | Wrong HTTP method, such as POST to the observations endpoint. |
| 422 | Missing or empty `postal_code`; the response includes a structured `errors` array. |
| 500 | Unexpected exception; the response hides its message and stack trace. |
| 501 | Authenticated, valid request reaches the extraction stub. |
| 503 | The scraper's API token is missing or empty. |

Errors use `application/problem+json` through `fastapi-problem-details`. Custom
handlers only map `NotImplementedError` to 501 and sanitize unexpected 500 errors.

## Run the API in Docker

From `scraper/`, with the environment variable set as above:

```sh
docker build -t metaspesa-scraper .
docker run --rm -p 8000:8000 -e SCRAPER_API_TOKEN --entrypoint uvicorn metaspesa-scraper api.app:app --app-dir src --host 0.0.0.0 --port 8000 --workers 1
```

Without the entry-point override, the image runs the existing batch worker.

## Planned NDJSON response

The versioned contract describes a future `application/x-ndjson` success response.
These records are examples, **not output produced by the current stub**:

```ndjson
{"type":"product","observation":{"name":"Leche entera","price_text":"1,25 €","category":"Lácteos","subcategory":"Leche","quantity_text":"1 L","image_url":"https://retailer.example/leche.jpg","brand":null}}
{"type":"completed","observation_count":1,"category_count":1}
```

Required observation fields: `name`, `price_text`, `category`, `subcategory`, and
`image_url`. `quantity_text` and `brand` may be null or omitted. Category labels and
product values retain retailer text; the contract contains no product ID.

A completed event is required for success. Once streaming starts, a failure
cannot replace the response with Problem Details; EOF without `completed` means
the scrape is incomplete. Extraction and browser lifecycle handling remain future
work.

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

These unit tests call the authentication function and error handlers directly;
they do not start an HTTP server, open browsers, or read real secrets.
