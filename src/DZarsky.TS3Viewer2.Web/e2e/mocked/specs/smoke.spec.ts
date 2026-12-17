import { expect, test } from "../test";

test("app loads successfully", async ({ page }) => {
  await page.goto("/");
  await expect(page).toHaveTitle(/TS3Viewer/);
});
