import { postApiV1UsersAuthToken } from "@/api";

const tokenStorageKey = "api_app_token";
const userRole = "User";

export type CurrentUser = {
  username: string;
  permissions: string[];
};

type TokenPayload = {
  sub?: string;
  role?: string;
  exp?: number;
  permissions?: string | string[];
};

let appTokenRequest: Promise<string> | null = null;

const decodePayload = (token: string): TokenPayload | null => {
  try {
    const payload = token.split(".")[1];
    if (!payload) {
      return null;
    }

    const base64 = payload.replace(/-/g, "+").replace(/_/g, "/");
    const json = new TextDecoder().decode(Uint8Array.from(atob(base64), (char) => char.charCodeAt(0)));
    return JSON.parse(json) as TokenPayload;
  } catch {
    return null;
  }
};

const isExpired = (payload: TokenPayload): boolean => !payload.exp || payload.exp * 1000 <= Date.now();

const getValidToken = (): string | null => {
  const token = localStorage.getItem(tokenStorageKey);
  const payload = token ? decodePayload(token) : null;

  return token && payload && !isExpired(payload) ? token : null;
};

const requestToken = async (login: string, secret: string): Promise<string> => {
  const result = await postApiV1UsersAuthToken({ body: { login, secret } });
  localStorage.setItem(tokenStorageKey, result.token);
  return result.token;
};

/**
 * Returns the stored token, or signs in as the anonymous app user. Concurrent callers share one request.
 */
export const ensureToken = async (): Promise<string> => {
  const token = getValidToken();
  if (token) {
    return token;
  }

  appTokenRequest ??= requestToken(import.meta.env.VITE_APP_LOGIN, import.meta.env.VITE_APP_SECRET).finally(() => {
    appTokenRequest = null;
  });

  return appTokenRequest;
};

export const signIn = (login: string, secret: string): Promise<string> => requestToken(login, secret);

export const signOut = (): void => {
  localStorage.removeItem(tokenStorageKey);
};

export const getCurrentUser = (): CurrentUser | null => {
  const token = getValidToken();
  const payload = token ? decodePayload(token) : null;

  if (!payload || payload.role !== userRole || !payload.sub) {
    return null;
  }

  const permissions = payload.permissions ?? [];

  return {
    username: payload.sub,
    permissions: Array.isArray(permissions) ? permissions : [permissions],
  };
};

export const hasAnyPermission = (user: CurrentUser | null, permissions: readonly string[]): boolean =>
  !!user &&
  (user.permissions.includes("SuperAdmin") || permissions.some((permission) => user.permissions.includes(permission)));
