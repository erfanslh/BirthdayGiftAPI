# API contract

`swagger.json` is the OpenAPI 3 description of the whole API: every route, request body, query parameter,
response body and error. It is the source for client code in any language.

- It is generated from the running API (Swashbuckle) and committed here, so clients don't need to run the backend.
- `OpenApiSnapshotTests` fails (locally and in CI) when the API and this file differ.
- Errors are ProblemDetails (`application/problem+json`); 400 validation errors add `errors: { field: [messages] }`.
- A 401 from a missing or invalid token has no body.

## After changing the API

```bash
UPDATE_OPENAPI=1 dotnet test --filter OpenApiSnapshotTests
```

PowerShell: `$env:UPDATE_OPENAPI = "1"; dotnet test --filter OpenApiSnapshotTests; Remove-Item Env:UPDATE_OPENAPI`

Commit the new `swagger.json` together with the API change, so the diff shows the contract change.

## Generating a client

Run these in the client project, pointing at this file (or at `/swagger/v1/swagger.json` of a running API in Development).

TypeScript (types only, e.g. the Angular app):

```bash
npx openapi-typescript path/to/openapi/swagger.json -o src/api/schema.d.ts
```

Other languages (Kotlin, Swift, Dart, C#, ...) with [OpenAPI Generator](https://openapi-generator.tech):

```bash
npx @openapitools/openapi-generator-cli generate -i path/to/openapi/swagger.json -g <kotlin|swift5|dart|csharp|...> -o out/
```

Nullable fields (`string?`, `DateOnly?`) are optional and nullable in the spec; every other field is required.
