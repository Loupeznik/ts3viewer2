import { expect, test } from "@playwright/test";
import { signIn, uniqueName, users } from "./support";

test.describe("Administration against the real stack", () => {
  test("login with a wrong password is rejected", async ({ page }) => {
    await page.goto("/admin");
    await page.getByLabel("Username").fill(users.admin.login);
    await page.getByLabel("Password").fill("definitely-wrong");
    await page.getByRole("button", { name: "Login" }).click();

    await expect(page.getByText("Invalid username or password")).toBeVisible();
    await expect(page.getByTestId("admin-layout")).toHaveCount(0);
  });

  test("admin signs in, sees all sections and signs out", async ({ page }) => {
    await signIn(page, users.admin);

    await expect(page.getByTestId("current-user")).toHaveText(users.admin.login);
    for (const section of ["Files", "Clients", "Channels", "Server", "API users"]) {
      await expect(page.getByRole("link", { name: section, exact: true })).toBeVisible();
    }
    await expect(page.getByTestId("server-info")).toBeVisible();

    await page.getByRole("button", { name: "Logout" }).click();
    await expect(page.getByText("Sign in")).toBeVisible();
  });

  test("session survives a page reload", async ({ page }) => {
    await signIn(page, users.admin);
    await page.reload();

    await expect(page.getByTestId("admin-layout")).toBeVisible();
  });

  test("admin sends a message to a channel", async ({ page }) => {
    await signIn(page, users.admin);
    await page.getByRole("link", { name: "Channels" }).click();

    await page.getByTitle("Send a message to the channel").first().click();
    await page.getByRole("dialog").getByLabel("Message", { exact: true }).fill("Hello from the e2e suite");
    await page.getByRole("dialog").getByRole("button", { name: "Send" }).click();

    await expect(page.getByText("Message sent")).toBeVisible();
    await expect(page.getByRole("dialog")).toHaveCount(0);
  });

  test("admin sends a global message", async ({ page }) => {
    await signIn(page, users.admin);
    await page.getByRole("link", { name: "Server", exact: true }).click();

    await page.getByTitle("Send global message").click();
    await page.getByRole("dialog").getByLabel("Message", { exact: true }).fill("Global hello from the e2e suite");
    await page.getByRole("dialog").getByRole("button", { name: "Send" }).click();

    await expect(page.getByText("Message sent")).toBeVisible();
  });

  test("clients page shows that no voice clients are connected", async ({ page }) => {
    await signIn(page, users.admin);
    await page.getByRole("link", { name: "Clients" }).click();

    await expect(page.getByText("No clients connected")).toBeVisible();
  });

  test("admin creates, updates and deletes an API user", async ({ page }) => {
    const login = uniqueName("e2e-user");
    await signIn(page, users.admin);
    await page.getByRole("link", { name: "API users" }).click();

    await page.getByTestId("add-user-btn").click();
    const createDialog = page.getByRole("dialog");
    await createDialog.getByLabel("Login").fill(login);
    await createDialog.getByLabel("Password").fill("password123");
    await createDialog.getByText("ClientAdmin").click();
    await createDialog.getByRole("button", { name: "Create" }).click();

    const row = page.getByRole("row", { name: new RegExp(login) });
    await expect(row).toContainText("ClientAdmin");
    await expect(row).toContainText("Active");

    await row.getByRole("button").first().click();
    const editDialog = page.getByRole("dialog");
    await editDialog.getByText("ChannelAdmin").click();
    await editDialog.getByText("Is active").click();
    await editDialog.getByRole("button", { name: "Update" }).click();

    await expect(row).toContainText("ChannelAdmin");
    await expect(row).toContainText("Inactive");

    await row.getByRole("button").last().click();
    await page.getByRole("dialog").getByRole("button", { name: "Delete" }).click();
    await expect(row).toHaveCount(0);
  });

  test("moderator only sees and opens the sections it is allowed to", async ({ page }) => {
    await signIn(page, users.moderator);

    await expect(page.getByRole("link", { name: "Clients" })).toBeVisible();
    await expect(page.getByRole("link", { name: "API users" })).toHaveCount(0);

    await page.goto("/admin/users");
    await expect(page.getByTestId("permission-denied")).toBeVisible();
  });

  test("user without permissions sees no admin sections", async ({ page }) => {
    await signIn(page, users.plain);

    await expect(page.getByRole("link", { name: "Clients" })).toHaveCount(0);
    await expect(page.getByRole("link", { name: "Files" })).toHaveCount(0);
  });

  test("registration code cannot be sent to a client that is not connected", async ({ page }) => {
    await page.goto("/admin");
    await page.getByRole("button", { name: "Register" }).click();
    const dialog = page.getByRole("dialog");
    await dialog.getByLabel("Login (your TeamSpeak unique ID)").fill("notConnectedUid1234567890=");
    await dialog.getByRole("button", { name: "Send code" }).click();

    await expect(page.getByText("No connected TeamSpeak client with this unique ID was found")).toBeVisible();
  });
});
