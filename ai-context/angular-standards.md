# Angular Standards

Applies to all front-end code in `web/` (Angular 22, TypeScript, strict mode).

## Hub structure

`web/` is one Angular app that hosts every app's pages:

```
web/src/app/
  shell/        login, launcher page, top bar, routing to each app
  core/         singletons: HTTP interceptors (auth, ProblemDetails), guards, auth state, token storage
  shared/       reusable dumb components, pipes, directives, models, Material theme
  apps/
    <app>/
      <app>.routes.ts
      components/  pages/  services/  models/
```

- Each app is **lazy-loaded** from the shell's routes: `{ path: 'conference', loadChildren: () => import('./apps/conference/conference.routes') }`.
- **Apps never import from other apps.** Code two apps need goes to `shared/` or `core/`. This keeps each app liftable into a microfrontend later.
- Microfrontends (Native Federation) are not used for now. Switch only when an app needs its own deploy schedule or the team grows enough to block each other's releases.
- Token storage sits behind one service in `core/`, so a future Capacitor build can swap browser storage for secure native storage without touching callers.

## Components

- Use **standalone** components, directives, and pipes. Do not create NgModules.
- Set `changeDetection: ChangeDetectionStrategy.OnPush` on every component.
- Use the **new control flow** (`@if`, `@for` with `track`, `@switch`, `@defer`). Never use `*ngIf`, `*ngFor`, or `*ngSwitch`.
- Use `inject()` for dependencies instead of constructor parameters.
- Use signal-based `input()`, `output()`, `model()`, and `viewChild()` instead of the decorator forms.
- Keep templates simple: no complex logic or function calls that do real work. Move it to `computed()` signals.

## State

- Use **signals** (`signal()`, `computed()`, `effect()`) for component and feature state.
- Use RxJS only for genuinely asynchronous or event-stream work (HTTP, debounced input). Convert at the boundary with `toSignal()` / `toObservable()`.
- Do not mutate signal values in place; use `set()` / `update()` with new objects or arrays.
- Avoid `effect()` for deriving state; use `computed()`.

## Routing and files

- Routes are lazy-loaded with `loadComponent` / `loadChildren`.
- One component, directive, or service per file. Use kebab-case file names (`question-list.component.ts`).

## API access

- Talk to the .NET APIs only through typed services using `HttpClient`. No `HttpClient` calls in components.
- API base URLs come from Angular environment files, never hard-coded.
- Define request/response types as interfaces that mirror the API DTOs. Never use `any`.
- The auth interceptor in `core/` attaches the access token and handles refresh. Map API `ProblemDetails` errors in one HTTP interceptor, not in each caller.

## Styling and layout

- **Angular Material** components with **SCSS**. Theme through Material's theming API and shared SCSS variables/mixins, not hard-coded colors.
- Layouts are **mobile-first and responsive**, so pages work on phones and in a future Capacitor build.
- Component styles are scoped to the component. Avoid `::ng-deep`.

## TypeScript

- `strict` stays on. Avoid `any` and non-null assertions (`!`) unless commented.
- Prefer `readonly`, `const`, and explicit return types on public methods.
- Use single quotes and 2-space indentation (match the Angular CLI defaults and Prettier).

## Testing

- Unit tests use **Vitest** (Angular CLI's `ng test` runner).
- Test behavior through the rendered DOM and public API, not private members.
- Every service and non-trivial component gets a spec file next to it (`*.spec.ts`).
- Mock HTTP with `provideHttpClientTesting()`, never real network calls.
