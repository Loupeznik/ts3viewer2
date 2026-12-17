import { expect, test } from "../test";

test.describe("Upload page", () => {
  test("only allowed audio files are sent and the result is listed", async ({ page }) => {
    let uploadedNames: string[] = [];
    await page.route("**/api/v1/files", async (route) => {
      const body = route.request().postDataBuffer()?.toString() ?? "";
      uploadedNames = [...body.matchAll(/filename="([^"]+)"/g)].map((match) => match[1]);
      await route.fulfill({ json: { successful: ["song.mp3"], failed: [] } });
    });

    await page.goto("/upload");
    await page.getByTestId("upload-input").setInputFiles([
      { name: "song.mp3", mimeType: "audio/mpeg", buffer: Buffer.from("ID3") },
      { name: "notes.txt", mimeType: "text/plain", buffer: Buffer.from("hello") },
    ]);

    await expect(page.getByText(/Skipped .*notes\.txt/)).toBeVisible();
    await page.getByRole("button", { name: "Upload 1" }).click();

    await expect(page.getByTestId("upload-successful")).toContainText("song.mp3");
    await expect(page.getByTestId("upload-failed")).toContainText("notes.txt");
    expect(uploadedNames).toEqual(["song.mp3"]);
  });
});
