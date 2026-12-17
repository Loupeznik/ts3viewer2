import { test as base } from "@playwright/test";
import { fakeToken } from "./fixtures/tokens";

export { expect } from "@playwright/test";

/**
 * Every page first fetches an anonymous app token, so the token endpoint is stubbed for all mocked tests.
 * Any other API call a test does not mock answers 404.
 */
export const test = base.extend<{ appToken: undefined }>({
  appToken: [
    async ({ page }, use) => {
      // Registered first so every test-specific route takes precedence; unmocked calls never reach a real API.
      await page.route("http://localhost:20800/**", (route) => route.fulfill({ status: 404, json: {} }));
      await page.route("**/api/v1/users/auth/token", (route) =>
        route.fulfill({ json: { token: fakeToken({ sub: "react-app", role: "App" }), expiresIn: 1 } }),
      );
      await use(undefined);
    },
    { auto: true },
  ],
});
