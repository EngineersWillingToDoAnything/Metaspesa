# REST API contract

`apps/server/src/RestApi/openapi.yaml` is the source for client API generation. The
server build keeps it updated. Do not edit `openapi_generated/` by hand.

Run `pnpm run generate-api` from `apps/client/` after server contract changes. It
generates TypeScript types and Zod schemas from the server YAML.

Docker generates these files during the client build. To build the client
image directly, run this command from the repository root:

```sh
docker build --build-context server_contract=./apps/server/src/RestApi -f apps/client/Dockerfile ./apps/client
```

OpenAPI 3.1 cannot describe HTTP `QUERY` operations. Product-query request
typing therefore lives in `lib/market-api-service.ts`; shared product response
schemas remain generated from the server's documented response components.
