import { useIsAuthenticated, useMsal } from "@azure/msal-react";
import { useTranslation } from "react-i18next";
import { Navigate } from "react-router";
import { loginRequest } from "../auth/msal";
import { Button } from "../components/ui/button";

export function LandingPage() {
  const { t } = useTranslation();
  const { instance } = useMsal();
  if (useIsAuthenticated()) return <Navigate to="/accounts" replace />;

  return (
    <main className="mx-auto flex min-h-screen max-w-xl flex-col justify-center gap-4 px-4">
      <h1 className="text-3xl font-semibold">{t("landing.title")}</h1>
      <p className="text-slate-600">{t("landing.body")}</p>
      <Button size="lg" className="self-start" onClick={() => void instance.loginRedirect(loginRequest)}>
        {t("landing.signIn")}
      </Button>
    </main>
  );
}
