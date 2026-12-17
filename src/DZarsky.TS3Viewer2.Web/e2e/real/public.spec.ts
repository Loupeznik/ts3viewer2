import { expect, test } from "@playwright/test";

test.describe("Public pages against the real stack", () => {
  test("home page shows the connected user count from the TeamSpeak server", async ({ page }) => {
    await page.goto("/");

    await expect(page.getByText("Currently connected users")).toBeVisible();
    await expect(page.getByText(/^\d+\/\d+$/)).toHaveText(/^0\/\d+$/);
  });

  test("status page lists the server and its default channel", async ({ page }) => {
    await page.goto("/status");

    await expect(page.getByTestId("server-name")).not.toBeEmpty();
    await expect(page.getByText("Default Channel")).toBeVisible();
  });

  test("connect page offers the configured server address", async ({ page }) => {
    await page.goto("/connect");

    await expect(page.locator("#server")).toHaveValue(/:9987$/);
  });

  test("audiobot page stays usable when no bot is running", async ({ page }) => {
    await page.goto("/bot");

    await expect(page.getByTestId("audiobot-controls")).toBeVisible();
    await expect(page.getByText("Currently not playing any song")).toBeVisible();
  });

  test("navigation works from the menu", async ({ page, isMobile }) => {
    await page.goto("/");

    if (isMobile) {
      await page.getByRole("button", { name: "Open main menu" }).click();
    }

    await page.getByRole("link", { name: "Server status" }).click();
    await expect(page).toHaveURL(/\/status$/);
  });
});
