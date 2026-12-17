import { useTranslation } from "react-i18next";
import { Link, useParams } from "react-router";
import { useTransfer } from "../api/queries";
import { StatusBadge } from "../components/StatusBadge";
import { buttonVariants } from "../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/card";
import { Alert } from "../components/ui/feedback";
import { formatMoney } from "../lib/money";

export function TransferDetailsPage() {
  const { t } = useTranslation();
  const { id = "" } = useParams();
  const { data: tr, isPending, isError } = useTransfer(id);

  if (isPending) return <p>{t("common.loading")}</p>;
  if (isError) return <Alert tone="danger">{t("common.error")}</Alert>;

  const rows: [string, string | null][] = [
    [t("transfers.from"), tr.sourceMaskedNumber],
    [t("transfers.to"), [tr.destinationMaskedName, tr.destinationMaskedNumber].filter(Boolean).join(" ") || null],
    [t("transfers.reference"), tr.reference],
    [t("transfers.created"), new Date(tr.createdAt).toLocaleString("en-IL")],
    [t("transfers.completed"), tr.completedAt ? new Date(tr.completedAt).toLocaleString("en-IL") : null],
    [t("transfers.reason"), tr.rejectionCode ? t(`rejection.${tr.rejectionCode}`) : null],
  ];

  return (
    <Card className="max-w-xl">
      <CardHeader>
        <CardTitle>{t("transfers.details")}</CardTitle>
        <div className="flex items-center gap-3">
          <span className="text-2xl font-semibold tabular-nums">{formatMoney(tr.amount, tr.currency)}</span>
          <StatusBadge status={tr.status} />
        </div>
      </CardHeader>
      <CardContent>
        <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
          {rows
            .filter(([, value]) => value)
            .map(([label, value]) => (
              <div key={label} className="contents">
                <dt className="text-slate-500">{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
        </dl>
        <Link to="/transfers" className={buttonVariants({ variant: "ghost", className: "mt-4" })}>
          {t("common.back")}
        </Link>
      </CardContent>
    </Card>
  );
}
