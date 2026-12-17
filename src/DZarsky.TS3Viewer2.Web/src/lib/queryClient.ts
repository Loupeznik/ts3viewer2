import { MutationCache, QueryCache, QueryClient } from "@tanstack/react-query";
import { isApiError } from "@/lib/api";
import { getCurrentUser, signOut } from "@/lib/auth";

export const sessionExpiredEvent = "ts3viewer:session-expired";

/**
 * A 401 means the stored token is no longer accepted. It is dropped so the next request fetches a fresh app token,
 * and a signed-in user is sent back to the login form.
 */
const handleUnauthorized = (error: unknown) => {
  if (!isApiError(error, 401)) {
    return;
  }

  const wasSignedIn = getCurrentUser() !== null;
  signOut();

  if (wasSignedIn) {
    window.dispatchEvent(new Event(sessionExpiredEvent));
  }
};

export const queryClient = new QueryClient({
  queryCache: new QueryCache({ onError: handleUnauthorized }),
  mutationCache: new MutationCache({ onError: handleUnauthorized }),
  defaultOptions: {
    queries: {
      retry: (failureCount, error) => failureCount < 2 && !isApiError(error, 403) && !isApiError(error, 404),
      refetchOnWindowFocus: false,
    },
  },
});
