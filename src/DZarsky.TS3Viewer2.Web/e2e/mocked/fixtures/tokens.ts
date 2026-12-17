const encode = (value: object) => Buffer.from(JSON.stringify(value)).toString("base64url");

/**
 * Builds an unsigned JWT. The mocked suite never reaches the real API, so only the payload matters to the app.
 */
export const fakeToken = (payload: { sub: string; role: string; permissions?: string[] }): string =>
  `${encode({ alg: "none", typ: "JWT" })}.${encode({ ...payload, exp: Math.floor(Date.now() / 1000) + 3600 })}.signature`;
