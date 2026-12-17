import { mockServerGroups, setupAdminAuth } from "../../fixtures/admin-auth";
import { expect, test } from "../../test";

test.describe("Admin permissions", () => {
  test("navigation only lists pages the user may access", async ({ page }) => {
    await setupAdminAuth(page, ["ClientAdmin"]);
    await mockServerGroups(page);
    await page.route("**/api/v1/server/info**", (route) => route.fulfill({ json: { name: "Test", status: "online" } }));

    await page.goto("/admin");

    await expect(page.getByRole("link", { name: "Clients" })).toBeVisible();
    await expect(page.getByRole("link", { name: "API users" })).toHaveCount(0);
    await expect(page.getByRole("link", { name: "Files" })).toHaveCount(0);
  });

  test("opening a page without permission shows a notice instead of the page", async ({ page }) => {
    await setupAdminAuth(page, ["ClientAdmin"]);
    let usersRequested = false;
    await page.route("**/api/v1/users?**", (route) => {
      usersRequested = true;
      return route.fulfill({ json: [] });
    });

    await page.goto("/admin/users");

    await expect(page.getByTestId("permission-denied")).toBeVisible();
    expect(usersRequested).toBe(false);
  });

  test("a rejected session returns the user to the login form", async ({ page }) => {
    await setupAdminAuth(page, ["SuperAdmin"]);
    await page.route("**/api/v1/users?**", (route) => route.fulfill({ status: 401, json: { title: "Unauthorized" } }));

    await page.goto("/admin/users");

    await expect(page.getByText("Sign in")).toBeVisible();
    expect(await page.evaluate(() => localStorage.getItem("api_app_token"))).toBeNull();
  });

  test("logging out shows the login form again", async ({ page }) => {
    await setupAdminAuth(page);
    await page.route("**/api/v1/server/info**", (route) => route.fulfill({ json: { name: "Test", status: "online" } }));

    await page.goto("/admin");
    await page.getByRole("button", { name: "Logout" }).click();

    await expect(page.getByText("Sign in")).toBeVisible();
  });
});
