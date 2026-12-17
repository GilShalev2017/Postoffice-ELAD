import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { useAccounts } from "../api/queries";
import { buttonVariants } from "../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/card";
import { Alert } from "../components/ui/feedback";
import { formatMoney } from "../lib/money";

export function DashboardPage() {
  const { t } = useTranslation();
  const { data: accounts, isPending, isError } = useAccounts();

  if (isPending) return <p>{t("common.loading")}</p>;
  if (isError) return <Alert tone="danger">{t("common.error")}</Alert>;

  return (
    <section className="flex flex-col gap-4">
      <h1 className="text-2xl font-semibold">{t("accounts.title")}</h1>
      <div className="grid gap-4 sm:grid-cols-2">
        {accounts.map((a) => (
          <Card key={a.id}>
            <CardHeader>
              <CardTitle>{t(`accounts.type.${a.type}`)}</CardTitle>
              <p className="text-sm text-slate-500">
                {t("accounts.number")}: <span className="font-mono">{a.accountNumber}</span>
              </p>
            </CardHeader>
            <CardContent className="flex items-end justify-between gap-4">
              <div>
                <p className="text-sm text-slate-500">{t("accounts.balance")}</p>
                <p className="text-2xl font-semibold tabular-nums">{formatMoney(a.balance, a.currency)}</p>
              </div>
              <Link to={`/accounts/${a.id}`} className={buttonVariants({ variant: "outline", size: "sm" })}>
                {t("accounts.history")}
              </Link>
            </CardContent>
          </Card>
        ))}
      </div>
    </section>
  );
}
