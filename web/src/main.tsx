import { EventType, type AuthenticationResult } from "@azure/msal-browser";
import { MsalProvider } from "@azure/msal-react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { StrictMode } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import { msalInstance } from "./auth/msal";
import "./i18n";
import "./index.css";

const queryClient = new QueryClient({
  defaultOptions: { queries: { retry: 1, refetchOnWindowFocus: false } },
});

async function start() {
  await msalInstance.initialize();

  // After the Entra redirect, remember who signed in.
  const result = await msalInstance.handleRedirectPromise();
  if (result?.account) msalInstance.setActiveAccount(result.account);
  msalInstance.addEventCallback((event) => {
    if (event.eventType === EventType.LOGIN_SUCCESS && event.payload) {
      msalInstance.setActiveAccount((event.payload as AuthenticationResult).account);
    }
  });

  createRoot(document.getElementById("root")!).render(
    <StrictMode>
      <MsalProvider instance={msalInstance}>
        <QueryClientProvider client={queryClient}>
          <App />
        </QueryClientProvider>
      </MsalProvider>
    </StrictMode>,
  );
}

start().catch((error: unknown) => {
  // Without this, a configuration problem (e.g. missing web/.env.local) leaves a blank page.
  console.error(error);
  document.getElementById("root")!.innerHTML =
    '<p style="padding:2rem;font-family:sans-serif;color:#b91c1c">The app could not start. ' +
    "Check that web/.env.local has the Entra settings (see .env.example), then restart npm run dev.</p>";
});
