# Migration job

From `apps/server`, inject `POSTGRES_CONNECTION_STRING` into the process
environment and run the checked-in job against the target PostgreSQL database.

```sh
dotnet run --project src/JobConsole -- jobs/migrate.yaml
```

For a Kubernetes Job, publish `src/JobConsole`, mount the YAML from the
same release, supply the connection string from a Secret and run
`dotnet JobConsole.dll /jobs/migrate.yaml`. The process runs once without
starting the API or seeding data.

Version 1 accepts one YAML document with a `useCase` name and a `params`
mapping. The `migrate` command requires an empty mapping. Applied migration
IDs must match the beginning of the release's ordered list.
The console applies all remaining migrations and verifies that the final
history matches this release. At Information level, EF Core logs the
migration IDs or reports that no migrations are pending. Higher log
thresholds can suppress those messages. Use the exit code to check success.

Exit code 0 means the history matched at the final check. A job or
connection configuration error exits with 2. Invalid history or migration
failure exits with 1. On any nonzero exit, block rollout and inspect
stderr and database history before retrying.

## Scrape job

Run `dotnet run --project src/JobConsole -- jobs/scrape-mercadona.yaml` from
`apps/server` with the target database connection and scraper endpoint and token
in the environment. The `scrape` command requires `market` and `postalCode`.
The checked-in configuration runs Mercadona ingestion once for postal code
`38320`. A later failure leaves earlier committed observations available.

## Adding a command

Implement `IJob` in `src/JobConsole/Jobs` and register it in
`src/JobConsole/Program.cs` with `AddKeyedScoped<IJob, YourJob>("useCaseName")`.
Validate the parameters in `ExecuteAsync` before calling the application
use case. The YAML reader checks the shared file format. The runner
resolves only the selected job. Configuration errors (`InvalidDataException`)
exit with 2. Other execution failures exit with 1.
