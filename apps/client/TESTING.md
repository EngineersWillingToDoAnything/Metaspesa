# Client Testing

Tests are split by cost and system boundary.

## Fast Tests

- Unit/regression: `pnpm run test:unit`
  - Stack: Vitest in Node.
  - Scope: pure logic, mappers, search params, auth validation, view models.
- Component: `pnpm run test:component`
  - Stack: Vitest, jsdom, Testing Library, jest-dom.
  - Scope: React UI behavior for Catalogue search and paging, product cards, Catalogue list selection, and shopping lists.

`pnpm run test` runs unit and component tests.

## REST contract changes

For changes to an endpoint or its request or response types, build the REST API to regenerate its checked-in OpenAPI contract. Then regenerate the client types and typecheck. Run these commands from the repository root.

```powershell
Set-Location apps/server
dotnet build src/RestApi/RestApi.csproj
Set-Location ../client
pnpm run generate-api
pnpm run typecheck
```

## Connected Tests

- Integration: `pnpm run test:integration`
  - Stack: Vitest with real REST client.
  - Scope: REST authentication for shopping lists and Catalog Administration, plus market reads.
  - Requires `REST_API_URL`; specs are skipped when it is unset.

Start required services from repository root against a fresh test database:

```powershell
docker compose -f apps/compose.yaml up -d db
docker compose -f apps/compose.yaml --profile tools run --rm -e SEED_PROFILE=integration -e 'INTEGRATION_CATALOG_ADMIN_PASSWORD=SecurePass1!' migrations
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
pnpm run test:browser:identity
pnpm run test:visual
pnpm run test:browser:all
```

The runner builds the client and API, seeds an isolated database, and serves both through the shared proxy at `http://localhost:3200`. It prints service logs on failure and removes its Compose project and test database after the run or on SIGINT and SIGTERM. Playwright writes reports and traces under `playwright-report/` and `test-results/`.

The identity smoke test serves the frontend on port 3200 and the API on port 3201. It checks that sign-out reaches the API origin, clears the cookie shared by tabs, and keeps a separate browser signed in.

Use `test:browser:all` when you need both Firefox suites. It builds the images once, runs the functional suite, then starts the visual suite with the same images and a fresh seeded database. If a functional test fails, the runner still runs the visual suite after successful cleanup and reports the failure in its exit code. Each suite writes its report and traces to a subdirectory named for its Playwright project.

Use two workers on constrained machines. When only tests changed, reuse images from a previous run with the same browser stack configuration. The runner still seeds a fresh database.

```powershell
pnpm run test:browser:all --workers=2
pnpm run test:browser market-search.spec.ts --reuse-images --workers=2
```

If a forced stop leaves port 3200 occupied, find the project name in the runner output or with `docker compose ls --all`. Once you confirm that the browser run has stopped, replace `<project-name>` below with its `metaspesa-browser-tests-<pid>` project name and run this from `apps/client/`.

```powershell
docker compose --env-file ../browser-tests.env.defaults -f ../compose.yaml -f ../compose.browser-tests.yaml -p '<project-name>' down --volumes
```

For a separate-origin stack, include `-f ../compose.browser-tests.separate-origins.yaml` before `-p`.

To run a spec against an already-running seeded stack, use Playwright directly.

```powershell
$env:PLAYWRIGHT_START_SERVER = 'false'
$env:PLAYWRIGHT_BASE_URL = 'http://localhost:3200'
pnpm exec playwright test --project=firefox-e2e market-search.spec.ts
```

For Catalogue UI changes, compare the [Field Notes v9 reference views](design-references/field-notes-v9/README.md) at both viewport sizes before review. CI compares the Linux Firefox baselines on Ubuntu 24.04. A local Windows run compares the Windows baselines. When a change intentionally alters the design, update and review the affected snapshots on both platforms with `--update-snapshots`.

```powershell
pnpm run test:browser --project=firefox-visual critical-visual.visual.spec.ts -g 'seeded Catalogue'
```

For Shopping detail changes, compare the rendered list with the agreed prototype revision at 390 × 844 and 1440 × 900 before review.

```powershell
pnpm run test:browser --project=firefox-visual critical-visual.visual.spec.ts -g 'seeded Shopping detail'
```

## Static analysis

For a file-scoped report with rule IDs and line numbers, run `pnpm exec eslint --format json <changed-files>`. For findings specific to SonarQube for IDE, open the changed file in VS Code and filter Problems to that file before copying the findings.
