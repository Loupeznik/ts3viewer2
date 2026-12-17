import { type APIRequestContext, expect, type Page } from "@playwright/test";

export const apiBaseUrl = process.env.E2E_API_URL ?? "http://localhost:20800";

export const users = {
  admin: { login: "e2e-admin", password: process.env.E2E_ADMIN_PASSWORD ?? "e2e-admin-password" },
  moderator: { login: "e2e-moderator", password: process.env.E2E_MODERATOR_PASSWORD ?? "e2e-moderator-password" },
  plain: { login: "e2e-plain", password: process.env.E2E_PLAIN_PASSWORD ?? "e2e-plain-password" },
};

export const uniqueName = (prefix: string) => `${prefix}-${Date.now()}-${Math.floor(Math.random() * 1000)}`;

export async function signIn(page: Page, user: { login: string; password: string }): Promise<void> {
  await page.goto("/admin");
  await page.getByLabel("Username").fill(user.login);
  await page.getByLabel("Password").fill(user.password);
  await page.getByRole("button", { name: "Login" }).click();
  await expect(page.getByTestId("admin-layout")).toBeVisible();
}

export async function apiToken(request: APIRequestContext, user: { login: string; password: string }): Promise<string> {
  const response = await request.post(`${apiBaseUrl}/api/v1/users/auth/token`, {
    data: { login: user.login, secret: user.password },
  });
  expect(response.status()).toBe(200);
  return (await response.json()).token;
}

/**
 * An ID3v2 header followed by MPEG audio frame headers, enough for the API's libmagic check to accept it as audio/mpeg
 */
export function mp3Bytes(): Buffer {
  const frame = Buffer.concat([Buffer.from([0xff, 0xfb, 0x90, 0x64]), Buffer.alloc(413)]);
  return Buffer.concat([Buffer.from([0x49, 0x44, 0x33, 0x03, 0, 0, 0, 0, 0, 0]), ...Array(8).fill(frame)]);
}
