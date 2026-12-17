import { useTranslation } from "react-i18next";
import { Button } from "../components/ui/button";

export function IdleWarningDialog({ open, onStay }: { open: boolean; onStay: () => void }) {
  const { t } = useTranslation();
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/40 p-4">
      <div
        role="alertdialog"
        aria-modal="true"
        aria-labelledby="idle-title"
        aria-describedby="idle-body"
        className="w-full max-w-sm rounded-xl bg-white p-6 shadow-lg"
      >
        <h2 id="idle-title" className="text-lg font-semibold">{t("idle.title")}</h2>
        <p id="idle-body" className="mt-2 text-sm text-slate-600">{t("idle.body")}</p>
        <Button className="mt-4 w-full" onClick={onStay} autoFocus>{t("idle.stay")}</Button>
      </div>
    </div>
  );
}
