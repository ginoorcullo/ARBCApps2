# apps

One folder per app, each with its own .NET API following Clean Architecture:

```
apps/<app>/
  <App>.Domain/
  <App>.Application/
  <App>.Infrastructure/
  <App>.Api/
  <app>.slnf               solution filter: this app + the shared projects it uses
  tests/
    <App>.UnitTests/         domain and application tests, no Docker
    <App>.IntegrationTests/  database, infrastructure and API tests, needs Docker
```

Rules:

- An app never references another app's projects. Shared code goes to `shared/`.
- Each app owns its PostgreSQL schemas and migrations, and never reads another app's tables.
- Each app has its own migrate tag (`<app>-migrate-*`) and deploy.

Here now: [`conference/`](conference/README.md). Planned: `hymns/`, `finance/`, `sermons/`.
