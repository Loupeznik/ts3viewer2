import type { ProblemDetails } from "@/api";
import { client } from "@/api/client.gen";
import { ensureToken } from "@/lib/auth";

const tokenEndpoint = "/api/v1/users/auth/token";

export class ApiError extends Error {
  readonly status: number;
  readonly problem: ProblemDetails | null;

  constructor(status: number, body: unknown) {
    const problem = typeof body === "object" && body !== null ? (body as ProblemDetails) : null;
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}`);
    this.status = status;
    this.problem = problem;
  }
}

export const isApiError = (error: unknown, status?: number): error is ApiError =>
  error instanceof ApiError && (status === undefined || error.status === status);

export const getErrorMessage = (error: unknown, fallback: string): string =>
  isApiError(error) && error.problem?.detail ? error.problem.detail : fallback;

client.setConfig({ baseUrl: import.meta.env.VITE_API_BASE_URL, throwOnError: true });

client.interceptors.request.use(async (request) => {
  if (!request.url.endsWith(tokenEndpoint)) {
    request.headers.set("Authorization", `Bearer ${await ensureToken()}`);
  }

  return request;
});

client.interceptors.error.use((error, response) => new ApiError(response?.status ?? 0, error));
