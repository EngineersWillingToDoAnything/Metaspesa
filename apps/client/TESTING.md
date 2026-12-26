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

## Browser tests

From `apps/client/`, install Firefox with `pnpm exec playwright install firefox`. Run the functional suite or pass a spec name to run a single journey.

```powershell
pnpm run test:browser
pnpm run test:browser market-search.spec.ts
```

The runner builds the client and API, seeds an isolated database, and serves both through the shared proxy at `http://localhost:3200`. It prints service logs on failure and removes its Compose project and test database on exit. Playwright writes reports and traces under `playwright-report/` and `test-results/`.

To run a spec against an already-running seeded stack, use Playwright directly.

```powershell
$env:PLAYWRIGHT_START_SERVER = 'false'
$env:PLAYWRIGHT_BASE_URL = 'http://localhost:3200'
pnpm exec playwright test --project=firefox-e2e market-search.spec.ts
```

For Catalogue UI changes, compare the [Field Notes v9 reference views](design-references/field-notes-v9/README.md) at both viewport sizes before review. Run the visual project on Windows to compare against the checked-in Firefox baselines. When a change intentionally alters the design, add `--update-snapshots` and review the resulting images.

```powershell
pnpm run test:browser --project=firefox-visual critical-visual.visual.spec.ts -g 'seeded Catalogue'
```

## Static analysis

For a file-scoped report with rule IDs and line numbers, run `pnpm exec eslint --format json <changed-files>`. For findings specific to SonarQube for IDE, open the changed file in VS Code and filter Problems to that file before copying the findings.
