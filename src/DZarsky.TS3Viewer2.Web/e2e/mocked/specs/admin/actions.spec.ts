import { mockServerGroups, setupAdminAuth } from "../../fixtures/admin-auth";
import { expect, test } from "../../test";

const client = {
  id: 7,
  channelId: 1,
  databaseId: 10,
  nickName: "TestUser",
  type: "FullClient",
  detail: { away: false, outputMuted: false, inputMuted: false, serverGroupIds: [1] },
};

test.describe("Admin actions", () => {
  test("kicking asks for confirmation, posts the kick and refreshes the client list", async ({ page }) => {
    await setupAdminAuth(page);
    await mockServerGroups(page);
    let clientRequests = 0;
    const kicks: string[] = [];
    await page.route("**/api/v1/server/clients?**", (route) => {
      clientRequests++;
      return route.fulfill({ json: [client] });
    });
    await page.route("**/api/v1/server/clients/7/kick", (route) => {
      kicks.push(route.request().method());
      return route.fulfill({ status: 200, body: "" });
    });

    await page.goto("/admin/clients");
    await expect(page.getByText("TestUser")).toBeVisible();
    const requestsBeforeKick = clientRequests;

    await page
      .getByRole("row", { name: /TestUser/ })
      .getByRole("button")
      .last()
      .click();
    await page.getByRole("menuitem", { name: "Kick" }).click();
    expect(kicks).toHaveLength(0);
    await page.getByRole("dialog").getByRole("button", { name: "Kick" }).click();

    await expect.poll(() => kicks).toEqual(["POST"]);
    await expect.poll(() => clientRequests).toBeGreaterThan(requestsBeforeKick);
  });

  test("a failed user creation keeps the dialog open and shows the server message", async ({ page }) => {
    await setupAdminAuth(page);
    await page.route("**/api/v1/users?**", (route) => route.fulfill({ json: [] }));
    await page.route("**/api/v1/users", (route) =>
      route.fulfill({ status: 409, json: { title: "Conflict", detail: "User already exists" } }),
    );

    await page.goto("/admin/users");
    await page.getByTestId("add-user-btn").click();
    const dialog = page.getByRole("dialog");
    await dialog.getByLabel("Login").fill("taken");
    await dialog.getByLabel("Password").fill("password123");
    await dialog.getByText("ClientAdmin").click();
    await dialog.getByRole("button", { name: "Create" }).click();

    await expect(page.getByText("User already exists")).toBeVisible();
    await expect(dialog).toBeVisible();
    await expect(dialog.getByLabel("Login")).toHaveValue("taken");
  });

  test("file names with special characters are encoded in the request path", async ({ page }) => {
    await setupAdminAuth(page);
    const deletedPaths: string[] = [];
    await page.route("**/api/v1/files", (route) => route.fulfill({ json: [{ fullName: "a#b?.mp3", name: "a#b?" }] }));
    await page.route("**/api/v1/files/*", (route) => {
      deletedPaths.push(new URL(route.request().url()).pathname);
      return route.fulfill({ status: 200, body: "" });
    });

    await page.goto("/admin/files");
    await page.getByTitle("Delete file").click();
    await page.getByRole("dialog").getByRole("button", { name: "Delete" }).click();

    await expect.poll(() => deletedPaths).toEqual(["/api/v1/files/a%23b%3F.mp3"]);
  });
});
