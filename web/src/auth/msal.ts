import { BrowserCacheLocation, PublicClientApplication } from "@azure/msal-browser";

/**
 * Entra External ID sign-in (D2). Authorization code flow with PKCE; tokens are kept in
 * memory only (D10). After a reload MSAL signs in again silently using the Entra session.
 */
export const msalInstance = new PublicClientApplication({
  auth: {
    clientId: import.meta.env.VITE_ENTRA_CLIENT_ID,
    authority: import.meta.env.VITE_ENTRA_AUTHORITY,
    redirectUri: window.location.origin,
    postLogoutRedirectUri: window.location.origin,
  },
  cache: { cacheLocation: BrowserCacheLocation.MemoryStorage },
});

export const loginRequest = { scopes: [import.meta.env.VITE_API_SCOPE] };
