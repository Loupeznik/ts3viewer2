import { defineConfig } from "@hey-api/openapi-ts";

export default defineConfig({
  input: process.env.OPENAPI_URL ?? "http://localhost:20800/openapi/v1.json",
  output: { path: "src/api" },
  plugins: [
    { name: "@hey-api/client-fetch", throwOnError: true },
    { name: "@hey-api/typescript", enums: "javascript" },
    { name: "@hey-api/sdk", responseStyle: "data" },
  ],
});
