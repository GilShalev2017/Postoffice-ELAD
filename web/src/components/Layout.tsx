import { useMsal } from "@azure/msal-react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { NavLink, Outlet } from "react-router";
import { IdleWarningDialog } from "../auth/IdleWarningDialog";
import { useIdleTimeout } from "../auth/useIdleTimeout";
import { cn } from "../lib/cn";
import { Button } from "./ui/button";

const navClass = ({ isActive }: { isActive: boolean }) =>
  cn("rounded-md px-3 py-2 text-sm font-medium", isActive ? "bg-emerald-50 text-emerald-800" : "text-slate-600 hover:bg-slate-100");

/** Shell for signed-in pages: navigation, sign-out and the idle timeout. */
export function Layout() {
  const { t } = useTranslation();
  const { instance, accounts } = useMsal();
  const queryClient = useQueryClient();

  const signOut = () => {
    queryClient.clear();
    void instance.logoutRedirect();
  };
  const { warning, stayActive } = useIdleTimeout(signOut);

  return (
    <div className="min-h-screen">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-2 px-4 py-3">
          <span className="mr-4 font-semibold text-emerald-800">{t("app.name")}</span>
          <nav className="flex flex-wrap gap-1" aria-label="Main">
            <NavLink to="/accounts" className={navClass}>{t("nav.accounts")}</NavLink>
            <NavLink to="/transfers" end className={navClass}>{t("nav.transfers")}</NavLink>
            <NavLink to="/transfers/new" className={navClass}>{t("nav.newTransfer")}</NavLink>
          </nav>
          <div className="ml-auto flex items-center gap-3">
            <span className="hidden text-sm text-slate-600 sm:inline">{accounts[0]?.name}</span>
            <Button variant="outline" size="sm" onClick={signOut}>{t("nav.signOut")}</Button>
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-4 py-6">
        <Outlet />
      </main>
      <IdleWarningDialog open={warning} onStay={stayActive} />
    </div>
  );
}
