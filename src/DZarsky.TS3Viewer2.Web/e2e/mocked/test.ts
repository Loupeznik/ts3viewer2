import { test as base } from "@playwright/test";
import { fakeToken } from "./fixtures/tokens";

export { expect } from "@playwright/test";

/**
 * Every page first fetches an anonymous app token, so the token endpoint is stubbed for all mocked tests.
 */
export const test = base.extend<{ appToken: undefined }>({
  appToken: [
    async ({ page }, use) => {
      await page.route("**/api/v1/users/auth/token", (route) =>
        route.fulfill({ json: { token: fakeToken({ sub: "react-app", role: "App" }), expiresIn: 1 } }),
      );
      await use(undefined);
    },
    { auto: true },
  ],
});
