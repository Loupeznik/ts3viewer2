import { defineConfig, devices } from "@playwright/test";

const isRealRun = process.env.E2E_TARGET === "real";

export default defineConfig({
  testDir: "./e2e",
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 2 : 0,
  reporter: [["html", { open: "never" }], ["list"]],
  use: {
    trace: "on-first-retry",
    screenshot: "only-on-failure",
    serviceWorkers: "block",
  },
  projects: [
    {
      name: "mocked",
      testDir: "./e2e/mocked/specs",
      fullyParallel: true,
      use: { ...devices["Desktop Chrome"], baseURL: "http://localhost:5173" },
    },
    {
      name: "real",
      testDir: "./e2e/real",
      fullyParallel: false,
      use: { ...devices["Desktop Chrome"], baseURL: process.env.E2E_BASE_URL ?? "http://localhost:20801" },
    },
    {
      name: "real-mobile",
      testDir: "./e2e/real",
      testMatch: /public\.spec\.ts/,
      use: { ...devices["Pixel 7"], baseURL: process.env.E2E_BASE_URL ?? "http://localhost:20801" },
    },
  ],
  workers: isRealRun ? 1 : undefined,
  webServer: isRealRun
    ? undefined
    : {
        command: "npm run start",
        url: "http://localhost:5173",
        reuseExistingServer: true,
      },
});
