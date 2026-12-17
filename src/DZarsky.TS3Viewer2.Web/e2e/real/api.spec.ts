import { expect, test } from "@playwright/test";
import { apiBaseUrl, apiToken, users } from "./support";

const api = (path: string) => `${apiBaseUrl}/api/v1${path}`;

test.describe("API authorization against the real stack", () => {
  test("anonymous callers only reach public endpoints", async ({ request }) => {
    expect((await request.get(api("/server/info"))).status()).toBe(200);
    expect((await request.get(api("/files"))).status()).toBe(401);
    expect((await request.get(api("/users"))).status()).toBe(401);
  });

  test("permissions are enforced per endpoint", async ({ request }) => {
    const plain = await apiToken(request, users.plain);
    const moderator = await apiToken(request, users.moderator);
    const headers = (token: string) => ({ Authorization: `Bearer ${token}` });

    const plainMessage = await request.post(api("/server/messages/global"), {
      headers: headers(plain),
      data: { message: "should not be sent" },
    });
    const moderatorUsers = await request.get(api("/users"), { headers: headers(moderator) });
    const moderatorGroups = await request.get(api("/server/groups"), { headers: headers(moderator) });

    expect(plainMessage.status()).toBe(403);
    expect(moderatorUsers.status()).toBe(403);
    expect(moderatorGroups.status()).toBe(200);
  });

  test("a non-admin cannot create a SuperAdmin", async ({ request }) => {
    const moderator = await apiToken(request, users.moderator);

    const response = await request.post(api("/users"), {
      headers: { Authorization: `Bearer ${moderator}` },
      data: { login: "escalation-attempt", secret: "password123", permissions: ["SuperAdmin"] },
    });

    expect(response.status()).toBe(403);
  });

  test("a moderator cannot put clients into the TeamSpeak admin group", async ({ request }) => {
    const moderator = await apiToken(request, users.moderator);
    const admin = await apiToken(request, users.admin);
    const groups = await (
      await request.get(api("/server/groups"), { headers: { Authorization: `Bearer ${admin}` } })
    ).json();
    const adminGroup = groups.find((group: { name: string }) => group.name === "Server Admin");

    const response = await request.post(api("/server/clients/1/permissions"), {
      headers: { Authorization: `Bearer ${moderator}` },
      data: { serverGroupId: adminGroup.id },
    });

    expect(response.status()).toBe(403);
  });

  test("errors never expose internal details", async ({ request }) => {
    const admin = await apiToken(request, users.admin);

    const response = await request.put(api("/files/missing.mp3/rename?newFileName=%2Fetc%2Fpasswd.mp3"), {
      headers: { Authorization: `Bearer ${admin}` },
    });
    const body = await response.text();

    expect(response.status()).toBe(400);
    expect(body).not.toContain("/app/");
    expect(body).not.toContain("Exception");
  });
});
