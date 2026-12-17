import { expect, test } from "@playwright/test";
import { mp3Bytes, signIn, users } from "./support";

// The API lowercases uploaded names and replaces anything but letters, digits and dots with "_".
const uniqueSongName = (prefix: string) => `${prefix}${Date.now()}${Math.floor(Math.random() * 1000)}`;

test.describe("Song files against the real stack", () => {
  test("a song is uploaded, renamed and deleted", async ({ page }) => {
    const name = uniqueSongName("e2esong");
    const renamed = `${name}renamed.mp3`;

    await page.goto("/upload");
    await page.getByTestId("upload-input").setInputFiles([
      { name: `${name}.mp3`, mimeType: "audio/mpeg", buffer: mp3Bytes() },
      { name: `${name}.mp3.txt`, mimeType: "text/plain", buffer: Buffer.from("not audio") },
    ]);
    await page.getByRole("button", { name: "Upload 1" }).click();
    await expect(page.getByTestId("upload-successful")).toContainText(`${name}.mp3`);
    await expect(page.getByTestId("upload-failed")).toContainText(`${name}.mp3.txt`);

    await page.goto("/bot");
    await expect(page.getByTestId("song-list")).toContainText(name, { ignoreCase: true });

    await signIn(page, users.admin);
    await page.getByRole("link", { name: "Files" }).click();
    const row = page.getByRole("row", { name: new RegExp(`${name}\\.mp3`, "i") });
    await expect(row).toBeVisible();

    await row.getByTitle("Rename file").click();
    await page.getByLabel("New name").fill(renamed);
    await page.getByRole("dialog").getByRole("button", { name: "Rename" }).click();
    const renamedRow = page.getByRole("row", { name: new RegExp(renamed, "i") });
    await expect(renamedRow).toBeVisible();

    await renamedRow.getByTitle("Delete file").click();
    await page.getByRole("dialog").getByRole("button", { name: "Delete" }).click();
    await expect(renamedRow).toHaveCount(0);
  });

  test("renaming outside the files directory is rejected", async ({ page }) => {
    const name = uniqueSongName("e2eguard");

    await page.goto("/upload");
    await page
      .getByTestId("upload-input")
      .setInputFiles({ name: `${name}.mp3`, mimeType: "audio/mpeg", buffer: mp3Bytes() });
    await page.getByRole("button", { name: "Upload 1" }).click();
    await expect(page.getByTestId("upload-successful")).toBeVisible();

    await signIn(page, users.admin);
    await page.getByRole("link", { name: "Files" }).click();
    const row = page.getByRole("row", { name: new RegExp(`${name}\\.mp3`, "i") });
    await row.getByTitle("Rename file").click();
    await page.getByLabel("New name").fill("../escaped.mp3");
    await page.getByRole("dialog").getByRole("button", { name: "Rename" }).click();

    await expect(page.getByText(/plain file name with an allowed audio extension/)).toBeVisible();
    await expect(page.getByRole("dialog")).toBeVisible();
    await expect(page.getByRole("row", { name: /escaped/i })).toHaveCount(0);
    await page.getByRole("dialog").getByRole("button", { name: "Cancel" }).click();
    await row.getByTitle("Delete file").click();
    await page.getByRole("dialog").getByRole("button", { name: "Delete" }).click();
    await expect(row).toHaveCount(0);
  });
});
