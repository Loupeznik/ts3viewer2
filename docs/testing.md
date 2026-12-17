# Testing

There are three test suites. All of them run locally; none needs a TeamSpeak client.

## Backend integration tests

`src/DZarsky.TS3Viewer2.Api.Tests` hosts the real API with `WebApplicationFactory`, a throwaway SQLite database and a temporary files directory. TeamSpeak and the AudioBot are replaced with NSubstitute fakes, so the tests cover authorization, validation, user management, file handling and error mapping without external services.

```bash
./scripts/test-backend.sh                                   # all tests
./scripts/test-backend.sh --filter-class "*UserTests"       # one class
```

The script runs the tests in the `mcr.microsoft.com/dotnet/sdk:10.0-alpine` container with `libmagic` installed, so no local .NET 10 runtime is needed. With a local .NET 10 SDK and libmagic you can also run `dotnet test --project src/DZarsky.TS3Viewer2.Api.Tests` (the solution opts into Microsoft.Testing.Platform in `src/global.json`).

What is covered, for example:

- `AuthorizationMatrixTests`: every endpoint against anonymous, app, user without permissions, user with the required permission and SuperAdmin callers.
- `UserTests`: login, registration with the TeamSpeak verification code, privilege escalation attempts, immediate effect of deactivation and revoked permissions.
- `FileTests`: upload validation, overwrite protection, path traversal on rename and delete.
- `ApiBehaviourTests`: status code mapping, validation limits, security headers and error responses without internal details.

## Mocked frontend tests

`npm run test:e2e` starts the Vite dev server and runs `e2e/mocked/specs` with Playwright. Every API call is stubbed with `page.route`, and `e2e/mocked/test.ts` stubs the app token request for all tests. Use these for UI behaviour that is hard to reproduce against a real server, for example a 401 during a session or a conflict when creating a user.

```ts
import { setupAdminAuth } from "../../fixtures/admin-auth";
import { expect, test } from "../../test";

test("opening a page without permission shows a notice", async ({ page }) => {
  await setupAdminAuth(page, ["ClientAdmin"]);
  await page.goto("/admin/users");
  await expect(page.getByTestId("permission-denied")).toBeVisible();
});
```

## Real-backend end-to-end tests

`npm run test:e2e:real` runs `e2e/real` against the Docker Compose stack: the built web image on port 20801, the API on 20800 and a real TeamSpeak server. It covers login, permission-based navigation, user management, channel and global messages, song upload, rename and delete, and API authorization. The public pages also run on a mobile viewport.

```bash
./scripts/e2e-up.sh
cd src/DZarsky.TS3Viewer2.Web
npm run test:e2e:real
```

The tests use the users seeded by `scripts/e2e-up.sh` and run one at a time because they share server state. The stack raises the API rate limits for this reason. Override the targets with `E2E_BASE_URL` and `E2E_API_URL`, and the seeded passwords with `E2E_ADMIN_PASSWORD`, `E2E_MODERATOR_PASSWORD` and `E2E_PLAIN_PASSWORD`.

Not covered by the real suite: actions that need a connected voice client (kick, ban, poke, server groups, completing a registration) and the AudioBot. The backend and mocked suites cover these.
