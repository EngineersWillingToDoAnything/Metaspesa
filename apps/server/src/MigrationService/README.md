# Integration seed

Set `SEED_PROFILE=integration` when running MigrationService against an integration-test database. The service migrates first, then inserts the fixtures below in one transaction. A seed error fails the process.

| Market | Product | Brand | Format | Price (EUR) | Observed on |
| --- | --- | --- | --- | ---: | --- |
| Integration Market A | Integration Milk 1L | Integration Brand | 1 l | 1.25 | 2026-01-01 |
| Integration Market A | Integration Bread | Integration Brand | 1 unit | 2.10 | 2026-01-01 |
| Integration Market B | Integration Pasta | Integration Brand | 1 kg | 3.40 | 2026-01-01 |

Catalogue search also has literal `Harvest %_` matches across Product and Brand names, including two Products with the same name across Markets. Its formats include 500 mL at EUR 1.20 and 500 g at EUR 2.40. The `Catalogue Paging` Brand has 25 Products across both Markets.

Rerunning the seed preserves existing fixture rows. Tests should create their own users, shopping lists, and purchases.

## Mercadona catalogue seed

Set `SEED_PROFILE=mercadona` for the first private deployment. After migrations,
the runner inserts Mercadona and the brands defined in the shipped server's
`ProductProcessing:KnownBrands` settings. The seed preserves existing rows and
runs in one transaction. Products and prices arrive through ingestion.

An absent, empty, or unrecognized seed profile only runs migrations.
