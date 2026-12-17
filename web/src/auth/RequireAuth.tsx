import { InteractionType } from "@azure/msal-browser";
import { MsalAuthenticationTemplate } from "@azure/msal-react";
import type { ReactNode } from "react";
import { useTranslation } from "react-i18next";
import { loginRequest } from "./msal";

/** Protected pages: redirects to the Entra sign-in page when there is no session. */
export function RequireAuth({ children }: { children: ReactNode }) {
  const { t } = useTranslation();
  return (
    <MsalAuthenticationTemplate
      interactionType={InteractionType.Redirect}
      authenticationRequest={loginRequest}
      loadingComponent={() => <p className="p-8">{t("common.loading")}</p>}
      errorComponent={() => <p className="p-8 text-red-600">{t("common.error")}</p>}
    >
      {children}
    </MsalAuthenticationTemplate>
  );
}
