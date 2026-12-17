import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { useTransfers } from "../api/queries";
import { StatusBadge } from "../components/StatusBadge";
import { Button } from "../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/card";
import { Alert } from "../components/ui/feedback";
import { Label, Select } from "../components/ui/form";
import { formatMoney } from "../lib/money";

export function TransfersPage() {
  const { t } = useTranslation();
  const [status, setStatus] = useState("");
  const transfers = useTransfers(status || undefined);
  const rows = transfers.data?.pages.flatMap((p) => p.items) ?? [];

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("transfers.title")}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex max-w-xs flex-col gap-1">
          <Label htmlFor="status">{t("transfers.status")}</Label>
          <Select id="status" value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">{t("history.all")}</option>
            <option value="Completed">{t("transfers.statusValue.Completed")}</option>
            <option value="Rejected">{t("transfers.statusValue.Rejected")}</option>
          </Select>
        </div>

        {transfers.isError && <Alert tone="danger">{t("common.error")}</Alert>}
        {transfers.isPending && <p>{t("common.loading")}</p>}
        {transfers.isSuccess && rows.length === 0 && <p className="text-slate-500">{t("common.none")}</p>}

        <ul className="divide-y divide-slate-100">
          {rows.map((tr) => (
            <li key={tr.id}>
              <Link to={`/transfers/${tr.id}`} className="flex flex-wrap items-center gap-3 py-3 hover:bg-slate-50">
                <span className="w-20 text-sm text-slate-500">{t(tr.direction === "Sent" ? "transfers.sent" : "transfers.received")}</span>
                <span className="flex-1 text-sm">
                  {tr.direction === "Sent"
                    ? `${tr.destinationMaskedName ?? ""} ${tr.destinationMaskedNumber ?? ""}`
                    : tr.sourceMaskedNumber}
                  <span className="block text-slate-500">{new Date(tr.createdAt).toLocaleString("en-IL")}</span>
                </span>
                <span className="tabular-nums">{formatMoney(tr.amount, tr.currency)}</span>
                <StatusBadge status={tr.status} />
              </Link>
            </li>
          ))}
        </ul>

        {transfers.hasNextPage && (
          <Button variant="outline" onClick={() => void transfers.fetchNextPage()} disabled={transfers.isFetchingNextPage}>
            {t("common.loadMore")}
          </Button>
        )}
      </CardContent>
    </Card>
  );
}
