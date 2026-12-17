import { InteractionRequiredAuthError } from "@azure/msal-browser";
import { loginRequest, msalInstance } from "../auth/msal";
import type { ProblemDetails } from "./types";

export class ApiError extends Error {
  constructor(public readonly status: number, public readonly problem: ProblemDetails) {
    super(problem.title ?? `Request failed with ${status}`);
  }
}

async function getAccessToken(): Promise<string> {
  const account = msalInstance.getActiveAccount() ?? msalInstance.getAllAccounts()[0];
  if (!account) {
    await msalInstance.loginRedirect(loginRequest);
    throw new Error("Redirecting to sign-in");
  }

  try {
    return (await msalInstance.acquireTokenSilent({ ...loginRequest, account })).accessToken;
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await msalInstance.acquireTokenRedirect({ ...loginRequest, account });
    }
    throw error;
  }
}

/** Calls the API with the bearer token. Errors come back as RFC 9457 Problem Details. */
export async function apiFetch<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = await getAccessToken();
  const response = await fetch(`${import.meta.env.VITE_API_BASE_URL}${path}`, {
    ...init,
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      Authorization: `Bearer ${token}`,
      ...init.headers,
    },
  });

  if (!response.ok) {
    const problem = (await response.json().catch(() => ({}))) as ProblemDetails;
    throw new ApiError(response.status, problem);
  }

  return (await response.json()) as T;
}
