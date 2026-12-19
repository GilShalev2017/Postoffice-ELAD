import { BrowserCacheLocation, PublicClientApplication } from "@azure/msal-browser";

/**
 * Entra External ID sign-in (D2): authorization code flow with PKCE via redirect.
 *
 * Tokens are kept in sessionStorage: per tab, cleared when the tab closes. D10 originally said
 * "memory only", but MSAL cannot do the redirect flow with in-memory storage (the state is lost
 * when the page leaves for the sign-in page: error in_mem_redirect_unavailable). The strict CSP in
 * staticwebapp.config.json limits the script-injection risk that memory-only storage addressed.
 */
export const msalInstance = new PublicClientApplication({
  auth: {
    clientId: import.meta.env.VITE_ENTRA_CLIENT_ID,
    authority: import.meta.env.VITE_ENTRA_AUTHORITY,
    redirectUri: window.location.origin,
    postLogoutRedirectUri: window.location.origin,
  },
  cache: { cacheLocation: BrowserCacheLocation.SessionStorage },
});

export const loginRequest = { scopes: [import.meta.env.VITE_API_SCOPE] };
