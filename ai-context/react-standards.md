# React Standards

Applies to all front-end code: the web app in `web/` and the shared TypeScript packages in `packages/` (React, TypeScript strict mode, built with Vite).

## Pinned stack

These are the only libraries for their job. Anything else needs approval (name the package and why).

| Job | Library |
|-----|---------|
| Build and dev server | Vite |
| Routing | React Router (data router: `createBrowserRouter`) |
| Server state (API data) | TanStack Query |
| Forms and validation | React Hook Form + Zod |
| UI components and theme | MUI (`@mui/material`); MUI X Data Grid (community) for large tables |
| Unit and component tests | Vitest + React Testing Library + `@testing-library/user-event` |
| Linting and formatting | ESLint (typescript-eslint, react-hooks plugin) + Prettier |

Use the current stable major of each. Do not mix in alternatives for the same job (no Redux, Axios, Formik, styled-components, Tailwind, Jest) without an approved change to this file.

## Hub structure

```
web/src/
  shell/        login, launcher page, top bar, router setup
  core/         app-wide: query client, auth provider, error boundary, MUI theme
  shared/       reusable presentational components
  apps/
    <app>/
      routes.tsx    the app's route objects, lazy-loaded by the shell
      pages/  components/
packages/
  models/       DTO types and Zod schemas that mirror the .NET API contracts
  api-client/   typed calls to each .NET API, ProblemDetails mapping, token handling
  hooks/        TanStack Query hooks and auth state (no DOM or MUI code)
```

- Each app is **lazy-loaded** from the shell's routes:
  `{ path: 'conference/*', lazy: () => import('./apps/conference/routes') }`.
- **Apps never import from other apps.** Code two apps need goes to `web/src/shared`, `web/src/core` or `packages/`. An ESLint `no-restricted-imports` rule enforces this.
- **Screens stay thin; logic lives in `packages/`.** Anything a future Expo mobile app could reuse (API calls, types, validation, data hooks, auth state) goes in `packages/`, which must not import React DOM, MUI or browser-only APIs. Browser-only pieces (like token storage) sit behind a small interface in `packages/` with the web implementation in `web/src/core`, so a mobile app can supply its own.
- Microfrontends are not used for now. Switch only when an app needs its own deploy schedule or the team grows enough to block each other's releases.

## Components

- Function components and hooks only. No class components.
- Follow the Rules of Hooks; the `react-hooks` ESLint rules must pass.
- One component per file. Components and their files use PascalCase (`QuestionList.tsx`); hooks are camelCase and start with `use` (`useQuestions.ts`).
- Named exports, except route modules where React Router's lazy loading expects specific exports.
- Props are typed with a `type`/`interface`; no `React.FC`.
- Keep JSX simple. Derive values during render (or with `useMemo` when measurably expensive); do not use `useEffect` to derive state.
- Lists always have stable `key`s from data ids, never array indexes.

## State

- **Server data lives only in TanStack Query** (through hooks in `packages/hooks`). Do not copy query results into `useState`.
- Local UI state uses `useState` / `useReducer`.
- App-wide state that is not server data (the signed-in user, theme) uses React Context in `web/src/core`. No other global state library without approval.
- Never mutate state in place; create new objects and arrays.

## API access

- Screens call hooks from `packages/hooks`; hooks call `packages/api-client`. No `fetch` calls in components.
- API base URLs come from Vite environment variables (`import.meta.env.VITE_*`), never hard-coded. `.env.*` files with real values are never committed.
- Request and response types come from `packages/models` and mirror the API DTOs. Never use `any`.
- `ProblemDetails` errors are mapped once, in `packages/api-client`, into a typed error that screens can show. The auth token is attached and refreshed in one place there too.
- HTTP calls use the built-in `fetch` through one small wrapper in `packages/api-client`; no HTTP client library. Timeouts use `AbortSignal.timeout()`. An upload that needs a progress bar uses `XMLHttpRequest` inside one `api-client` function, since `fetch` cannot report upload progress.

## Forms

- React Hook Form with a Zod schema from `packages/models` via the Zod resolver. Client-side validation mirrors the API's FluentValidation rules; the API stays the source of truth.

## Styling and layout

- MUI components themed through one theme in `web/src/core`. No hard-coded colors or spacing values; use theme tokens via `sx` or `styled`.
- Layouts are **mobile-first and responsive** (MUI breakpoints).
- No global CSS beyond the theme's baseline.

## TypeScript

- `strict` stays on. Avoid `any` and non-null assertions (`!`) unless a comment explains why.
- Prefer `readonly`, `const`, and explicit return types on exported functions.
- Single quotes and 2-space indentation, enforced by Prettier.

## Testing

- Unit and component tests use **Vitest** and **React Testing Library**. Test behavior through the rendered DOM and user events, not internal state.
- Every hook in `packages/hooks`, every function in `packages/api-client`, and every non-trivial component gets a test file next to it (`*.test.ts` / `*.test.tsx`).
- Mock HTTP at the `packages/api-client` boundary; never make real network calls in tests.

## Dependencies and upgrades

React apps rely on several independent libraries, so upgrades are kept small and routine:

- The lockfile (`package-lock.json`) is committed; CI installs with `npm ci`.
- Dependabot (configured when `web/` is scaffolded) opens grouped weekly update PRs and security alerts, with a cooldown of a few days before suggesting brand-new versions. Each PR merges only when CI passes.
- **Install scripts are off:** a project `.npmrc` sets `ignore-scripts=true`, so packages cannot run code automatically during `npm install` (the route used in the March 2026 Axios compromise). Set this up and verify the build when `web/` is scaffolded. A package that genuinely needs its install script gets it run explicitly (e.g. `npm rebuild <package>`), documented in the PR that adds it.
- Upgrade one major version at a time, in its own PR, with tests.
- Prefer well-established, actively maintained libraries; avoid small single-purpose packages.
- Screens use libraries through our own hooks and components where practical, so an upgrade or swap touches one place.
