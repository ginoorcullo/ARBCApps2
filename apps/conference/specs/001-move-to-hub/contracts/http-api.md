# Contract: Conference HTTP API and live updates

**Feature**: [../spec.md](../spec.md) (FR-001 to FR-003) | Research R5

Only the **addresses** change. Request bodies, response bodies, status codes, `ProblemDetails`
shapes and the role each endpoint needs stay exactly as in the old service. One message text
changes, because it names an address: saving a queue order without `version` now says to copy it
from `GET /api/conference/questions/queue`. The old service
keeps its old addresses. This table applies to the new service only.

Roles: Admin > Host > CoHost; Speaker is separate. "CoHost+" = CoHost, Host or Admin.
"Speaker/Admin" = Speaker or Admin.

## Controllers

| Method | Old address | New address | Access |
| --- | --- | --- | --- |
| POST | `/api/auth/signup` | `/api/conference/auth/signup` | Admin |
| POST | `/api/auth/login` | `/api/conference/auth/login` | Anonymous |
| POST | `/api/auth/change-password` | `/api/conference/auth/change-password` | Signed in |
| POST | `/api/auth/logout` | `/api/conference/auth/logout` | Anonymous |
| POST | `/api/auth/refresh-token` | `/api/conference/auth/refresh-token` | Anonymous |
| POST | `/api/auth/forgot-password` | `/api/conference/auth/forgot-password` | Anonymous |
| POST | `/api/auth/reset-password` | `/api/conference/auth/reset-password` | Anonymous |
| GET | `/api/auth/me` | `/api/conference/auth/me` | Signed in |
| GET | `/api/display` | `/api/conference/display` | Admin |
| GET | `/api/display/switch` | `/api/conference/display/switch` | CoHost+ |
| PUT | `/api/display/switch` | `/api/conference/display/switch` | Host or Admin |
| POST | `/api/questions` | `/api/conference/questions` | Anonymous (rate-limited) |
| GET | `/api/questions` | `/api/conference/questions` | CoHost+ |
| GET | `/api/questions/{id}` | `/api/conference/questions/{id}` | CoHost+ |
| POST | `/api/questions/{id}/queue` | `/api/conference/questions/{id}/queue` | CoHost+ |
| POST | `/api/questions/{id}/reject` | `/api/conference/questions/{id}/reject` | CoHost+ |
| POST | `/api/questions/{id}/done` | `/api/conference/questions/{id}/done` | Host or Admin |
| POST | `/api/questions/{id}/send-back` | `/api/conference/questions/{id}/send-back` | Host or Admin |
| GET | `/api/questions/queue` | `/api/conference/questions/queue` | CoHost+ |
| PUT | `/api/questions/queue/order` | `/api/conference/questions/queue/order` | Host or Admin |
| GET | `/api/presentations` | `/api/conference/presentations` | Speaker/Admin |
| GET | `/api/presentations/speakers` | `/api/conference/presentations/speakers` | Admin |
| POST | `/api/presentations/uploads` | `/api/conference/presentations/uploads` | Speaker/Admin |
| PUT | `/api/presentations/uploads/{uploadId}/pages/{n}` | `/api/conference/presentations/uploads/{uploadId}/pages/{n}` | Speaker/Admin |
| POST | `/api/presentations/uploads/{uploadId}/complete` | `/api/conference/presentations/uploads/{uploadId}/complete` | Speaker/Admin |
| DELETE | `/api/presentations/uploads/{uploadId}` | `/api/conference/presentations/uploads/{uploadId}` | Speaker/Admin |
| GET | `/api/presentations/{id}/pages/{n}` | `/api/conference/presentations/{id}/pages/{n}` | Speaker/Admin |
| DELETE | `/api/presentations/{id}` | `/api/conference/presentations/{id}` | Speaker/Admin |
| GET | `/api/presentations/screen` | `/api/conference/presentations/screen` | Speaker/Admin |
| PUT | `/api/presentations/screen` | `/api/conference/presentations/screen` | Speaker/Admin |
| DELETE | `/api/presentations/screen` | `/api/conference/presentations/screen` | Speaker/Admin |

Implemented by changing each controller's `[Route("api/[controller]")]` to
`[Route("api/conference/[controller]")]`; action routes are unchanged.

## Live updates (SignalR, WebSockets only)

| Hub | Old path | New path | Access |
| --- | --- | --- | --- |
| Questions | `/hubs/questions` | `/hubs/conference/questions` | CoHost+ |
| Presentation | `/hubs/presentation` | `/hubs/conference/presentation` | Speaker/Admin |

Unchanged: the `access_token` and `screen` query keys, the `hosts`/`display` groups, the message
contracts (`QuestionsChangedMessage`, `PresentationChangedMessage`), and the origin check against
the CORS allow-list for every path under `/hubs`.

## Host endpoints (not Conference resources)

| Path | Change | Note |
| --- | --- | --- |
| `GET /health` | None | Anonymous. Body `Healthy`, header `X-App-Commit` = `RENDER_GIT_COMMIT`. Render's health check and the migrate workflow's "is it live" check |
| `/swagger` | None | Development only; 404 in Production |

## Tests that pin this contract

`Conference.IntegrationTests/Api/Controllers/RoutingTests` and `ControllerLayoutTests` assert the
`api/conference/` prefix, and every endpoint, hub and access-matrix test uses the new
addresses.
