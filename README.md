# Metaspesa

Metaspesa manages shopping lists and tracks supermarket product prices.

- `apps/client/`: Next.js/React frontend.
- `apps/server/`: .NET REST API and PostgreSQL persistence.
- `apps/scraper/`: Python API for supermarket catalogue extraction.

Feature requests and planned work are tracked in [GitHub issues](https://github.com/gianluisdiana/Metaspesa/issues).

## Observability

The local observability stack collects OpenTelemetry logs, metrics, and traces with
Alloy and stores them in Loki, Mimir, and Tempo. Grafana is provisioned with the
matching data sources, dashboards, alert, and trace-to-log correlation.

Telemetry uses authenticated TLS by default, with two Alloy collectors behind
a health-checked endpoint. Observability now runs as its own Compose project;
the default application stack does not start LGTM or require telemetry secrets.
Metaspesa dashboards, alerts, PostgreSQL datasource and rules live in `telemetry/`.
See [the application telemetry guide](telemetry/README.md) to opt into telemetry.
The observability platform is maintained in a separate repository; use that
checkout's README for standalone deployment and certificate management.

## Run locally

Prerequisites: Docker with Compose 2.24 or newer.

Copy `apps/.env.example` to `apps/.env` and replace its password placeholders.
Create `apps/secrets/jwt_secret_key` with a random signing key of at least 32 bytes.
Keep these files private and preserve existing values. Run these commands from
the repository root.

```sh
docker compose -f apps/compose.yaml up -d db
```

No collector endpoint is configured in this default mode: client and scraper
exporters stay off, and the server/migration runner register no OTLP exporter.
The application owns the read-only Grafana database role.
`GRAFANA_DB_PASSWORD` sets the password for that role.
Run migrations explicitly for a fresh database or a release with schema changes:

```sh
docker compose -f apps/compose.yaml run --rm --build migrations
```

Start the API and client:

```sh
docker compose -f apps/compose.yaml up --build -d server client
```

Before starting catalogue ingestion, create any missing Markets and Brands;
ingestion does not create them automatically. Register a dedicated account and
assign it the `CatalogAdmin` role in PostgreSQL (`identity.users.role_id`, using
the role ID from `identity.roles`).

After assigning the role, request a fresh token with
`POST /api/v1/auth/tokens` and `{"username":"...","password":"..."}`.
Send the returned `accessToken` as `Authorization: Bearer <accessToken>` to:

- `POST /api/v1/markets` with `{"name":"Mercadona","logoUrl":null}`.
- `POST /api/v1/brands` with `{"name":"Hacendado"}`.

Set `SCRAPER_API_TOKEN` to a shared random token and
`MARKET_SCRAPING_ENABLED=true` in `apps/.env`, then recreate the server and scraper.
The server ingests at startup and daily. Configure `MarketScraping:Interval`,
`:Markets`, and `:PostalCode` in server settings to change this schedule.
Set `MarketScraping__Markets` to a comma-separated list to replace the entire
configured market list from the environment.
`ProductProcessing` holds brand names and aliases. Ingestion quarantines
observations whose brands cannot be resolved and continues with the remaining products.
The API waits for a healthy database and scraper. Open the client at
http://localhost:3000 and the API at http://localhost:4001.

```sh
docker compose -f apps/compose.yaml down
```

## Manual private deployment

Use the private Compose overlay with Tailscale Serve on the deployment host.
Use Docker Engine 28 or newer on that host for
[loopback port isolation](https://docs.docker.com/engine/network/port-publishing/)
and Compose 2.24.4 or newer. Keep the existing local Compose commands for development.

On an amd64 Linux builder or a Windows Docker Desktop Linux engine, copy
`apps/.env.example` to `apps/.env` if needed for Compose to load the build
configuration. From the repository root, run the following in a POSIX shell
(use environment variables of the same names in PowerShell).

```sh
export METASPESA_VERSION="ideapad-$(git rev-parse --short HEAD)"
export METASPESA_ORIGIN=https://ideapad.example.ts.net # Placeholder for build-time Compose interpolation
docker compose -f apps/compose.yaml -f apps/compose.private.yaml --profile tools build &&
  docker save -o metaspesa-images.tar \
    "gianluisdiana/metaspesa_rest_api:$METASPESA_VERSION" \
    "gianluisdiana/metaspesa_migrations:$METASPESA_VERSION" \
    "gianluisdiana/metaspesa_client:$METASPESA_VERSION" \
    "gianluisdiana/metaspesa_scraper:$METASPESA_VERSION"
```

Copy the archive and the Compose and proxy configuration to the host. Create
the host's own `apps/.env` and JWT signing key using the local setup instructions
above. In `apps/.env` set `METASPESA_VERSION` to the archive's tag,
`METASPESA_ORIGIN` to the exact Tailscale HTTPS origin without a trailing slash,
and `MARKET_SCRAPING_ENABLED=false` for the first boot. Keep the env file and
JWT key readable only by the operator. Use a fresh tag for each distinct build.

From the deployed checkout, run:

```sh
sudo docker load -i metaspesa-images.tar &&
sudo docker compose --env-file apps/.env -f apps/compose.yaml -f apps/compose.private.yaml up -d --wait db &&
sudo docker compose --env-file apps/.env -f apps/compose.yaml -f apps/compose.private.yaml run --rm --no-deps --pull never -e SEED_PROFILE=mercadona migrations &&
sudo docker compose --env-file apps/.env -f apps/compose.yaml -f apps/compose.private.yaml up -d --no-build --wait
```

Before starting Serve, enable HTTPS certificates on the tailnet and configure
[Tailscale grants](https://tailscale.com/docs/features/access-control/grants)
for the host. Permit TCP 443 from the invited identities and TCP 22 only from the
operator. Check for broad rules that would also grant access. Use key-only OpenSSH
and restrict TCP 22 on non-Tailscale host interfaces using the host firewall.
Verify operator SSH from a second session before inviting guests. Keep Funnel disabled.

Check the app and API through the proxy before enabling Serve.

```sh
curl -fsS http://127.0.0.1:8088/ -o /dev/null &&
curl -fsS http://127.0.0.1:8088/api/v1/markets -o /dev/null &&
sudo tailscale serve --bg http://127.0.0.1:8088
```

Verify that Compose publishes only `127.0.0.1:8088`. From a phone on cellular,
open the private HTTPS address, sign in, and save and reload a shopping-list edit.
Verify that the guest cannot reach SSH or the raw application ports. Disconnect
Tailscale and verify the app is unreachable. Reconnect and verify that revoking
the guest's Tailscale access blocks app requests even with an existing session.

### First Mercadona scrape

The `mercadona` seed profile adds the market and the brand names recognized by
the shipped product processor. It is safe to run again. Set a shared random
`SCRAPER_API_TOKEN` and change `MARKET_SCRAPING_ENABLED` to `true` in `apps/.env`.
The private overlay selects only Mercadona for postal code `38320`. The server
scrapes on startup and once every 24 hours.

From the deployed checkout on the IdeaPad, use a POSIX shell. Before restarting
the server, sign in from a phone and open the shopping list. Start recording
container resource usage and host swap activity in separate SSH sessions.

```sh
sudo docker stats --format '{{.Name}} {{.CPUPerc}} {{.MemUsage}} {{.BlockIO}}' | tee mercadona-docker-stats.log
```

```sh
vmstat -w -t 5 | tee mercadona-vmstat.log
```

```sh
sudo docker events --filter type=container --filter label=com.docker.compose.project=metaspesa-private \
  --filter event=start --filter event=die --filter event=oom --filter event=restart | tee mercadona-container-events.log
```

In the deployment session, record the starting state and start the scrape.

```sh
private_compose() {
  sudo docker compose --env-file apps/.env -f apps/compose.yaml -f apps/compose.private.yaml "$@"
}
container_state() {
  sudo docker inspect --format '{{.Name}} {{.Id}} restarts={{.RestartCount}} oom={{.State.OOMKilled}}' $(private_compose ps -aq)
}
container_state
free -h
scrape_started_at=$(date -Is)
private_compose up -d --no-build --wait scraper server
private_compose logs -f --since "$scrape_started_at" server scraper
```

Between the server's `Scraping market 'Mercadona' at postal code '38320'` and
`Finished scraping market 'Mercadona'` messages, save a shopping-list edit from
a phone through the private HTTPS origin. Reload the page to confirm the edit
persisted. After the run, open the Mercadona catalogue and verify prices appear.

After the completion message, stop following the logs and record the ending
state in the same deployment session. Stop the resource monitors after capturing
the final samples.

```sh
scrape_finished_at=$(date -Is)
container_state
free -h
sudo journalctl -k --since "$scrape_started_at" --until "$scrape_finished_at" --grep='oom-kill|Out of memory|Killed process'
```

## Server scraper HTTP client

Compose starts the [scraper API](apps/scraper/README.md) alongside the server.

Server configuration:

- `ScraperApi__BaseAddress`: default `http://localhost:8000/`.
- `ScraperApi__Token`: fallback when `/run/secrets/scraper_api_token` is absent.
- `ScraperApi__TimeoutSeconds`: 60 per attempt by default and 300 in the private overlay.
- `ScraperApi__MaxAttempts`: three attempts by default, including the first request.

Use the same token on both services. Kiota generates the client during server
builds through `apps/server/Directory.Build.targets`.
After API changes, export the contract with
`cd apps/scraper && uv run python src/export_openapi.py`, then rebuild the server.

Direct Docker builds from the repository root require
`--build-context scraper_contract=./apps/scraper/openapi`.
Compose and CI supply this automatically.

## Optional telemetry

Prepare the separate observability checkout's `.env` and certificates according
to its README. Set `OBSERVABILITY_SECRETS_DIR` in `apps/.env` to that
checkout's secrets directory. Follow the
[telemetry setup instructions](telemetry/README.md#enable-telemetry) to select
the checkout and set the absolute Metaspesa asset path before starting both
projects. Then run from this repository's root:

```sh
docker compose --env-file apps/.env --env-file "${observabilityDir}/.env" -f "${observabilityDir}/compose.yaml" -f telemetry/compose.observability.yaml up -d
docker compose -f apps/compose.yaml -f telemetry/compose.yaml up --build -d
```

Observability owns the shared network and starts first. The application adapter
attaches services and database without starting or owning any LGTM services.
Grafana is at http://localhost:3001 (`admin`, password from the observability
checkout's `.env`, unless its deployment settings customize these defaults).
Both projects stop independently; see the telemetry guide for matching shutdown
commands and switching back to application-only mode.

See the separate observability checkout's README for label policy, batching
and memory limits, trace retention, Mimir recording rules, secure telemetry
transport, certificate renewal, HA behavior, and validation procedures.
