import type { Page } from "@playwright/test";
import { fakeToken } from "./tokens";

export async function setupAdminAuth(page: Page, permissions: string[] = ["SuperAdmin"]): Promise<void> {
  const token = fakeToken({ sub: "testadmin", role: "User", permissions });
  await page.addInitScript((value) => localStorage.setItem("api_app_token", value), token);
}

export async function mockServerGroups(page: Page): Promise<void> {
  await page.route("**/api/v1/server/groups**", (route) => {
    route.fulfill({
      json: [
        { id: 1, name: "Admin", serverGroupType: "NormalGroup" },
        { id: 2, name: "Guest", serverGroupType: "NormalGroup" },
      ],
    });
  });
}
