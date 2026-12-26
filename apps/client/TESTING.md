# Client Testing

Tests are split by cost and system boundary.

## Fast Tests

- Unit/regression: `pnpm run test:unit`
  - Stack: Vitest in Node.
  - Scope: pure logic, mappers, search params, auth validation, view models.
- Component: `pnpm run test:component`
  - Stack: Vitest, jsdom, Testing Library, jest-dom.
  - Scope: React UI behavior for Catalogue search and paging, product cards, the add-to-list dialog, shopping lists, and the price-history shell.

`pnpm run test` runs unit and component tests.

## Connected Tests

- Integration: `pnpm run test:integration`
  - Stack: Vitest with real REST client.
  - Scope: REST authentication contract for shopping lists and market reads.
  - Requires `REST_API_URL`; specs are skipped when it is unset.

Start required services from repository root against a fresh test database:

```powershell
docker compose -f apps/compose.yaml up -d db
docker compose -f apps/compose.yaml --profile tools run --rm -e SEED_PROFILE=integration migrations
docker compose -f apps/compose.yaml up -d server
```

Then run integration tests from `apps/client/`:

```powershell
$env:REST_API_URL = 'http://localhost:4001/api/v1'
pnpm run test:integration
```

- E2E smoke: `pnpm run test:e2e`
  - Stack: Playwright Firefox against Next.js plus real backend.
  - Scope: page smoke, registration and sign-in, Catalogue search and product selection with seeded fixtures, and Shopping navigation.

- Visual: `pnpm run test:visual`
  - Stack: Playwright screenshots.
  - Scope: screenshot render coverage for markets, shopping, and evolution pages.

E2E and visual specs live under `test/e2e` so every test type is grouped under one tree.

For full-stack browser tests, start the seeded integration API with the commands above. Then start the client from the repository root.

```powershell
docker compose -f apps/compose.yaml up --build -d client
```

Then run Playwright from `apps/client/`.

```powershell
$env:PLAYWRIGHT_START_SERVER = 'false'
pnpm run test:e2e
pnpm run test:visual
```
