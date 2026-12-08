# workflows

CI and migration workflows will live here, one set per deployable, filtered by path:

- web: builds and tests on changes in `web/`
- identity and each app API: build and test on changes in their folder or `shared/`
- migrate workflows per app, triggered by `<app>-migrate-*` tags

See `ai-context/hosting.md`.
