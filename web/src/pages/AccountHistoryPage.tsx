import { useState } from "react";
import { useTranslation } from "react-i18next";
import { useParams } from "react-router";
import { type HistoryFilters, useAccount, useTransactions } from "../api/queries";
import { Button } from "../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/card";
import { Input, Label, Select } from "../components/ui/form";
import { Alert } from "../components/ui/feedback";
import { cn } from "../lib/cn";
import { formatMoney, isNegative } from "../lib/money";

/** Date input (yyyy-mm-dd, local) to an ISO instant at local midnight. */
const toIso = (date: string, addDay = false) => {
  if (!date) return undefined;
  const d = new Date(`${date}T00:00:00`);
  if (addDay) d.setDate(d.getDate() + 1); // "to" is inclusive in the UI, exclusive in the API
  return d.toISOString();
};

export function AccountHistoryPage() {
  const { t } = useTranslation();
  const { id = "" } = useParams();
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [direction, setDirection] = useState<"" | "In" | "Out">("");

  const filters: HistoryFilters = { from: toIso(from), to: toIso(to, true), direction: direction || undefined };
  const account = useAccount(id);
  const history = useTransactions(id, filters);
  const rows = history.data?.pages.flatMap((p) => p.items) ?? [];
  const currency = account.data?.currency ?? "ILS";

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t("history.title")}</CardTitle>
        {account.data && (
          <p className="text-sm text-slate-500">
            {t(`accounts.type.${account.data.type}`)} · <span className="font-mono">{account.data.accountNumber}</span> ·{" "}
            {formatMoney(account.data.balance, currency)}
          </p>
        )}
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="grid gap-3 sm:grid-cols-3">
          <div className="flex flex-col gap-1">
            <Label htmlFor="from">{t("history.from")}</Label>
            <Input id="from" type="date" value={from} onChange={(e) => setFrom(e.target.value)} />
          </div>
          <div className="flex flex-col gap-1">
            <Label htmlFor="to">{t("history.to")}</Label>
            <Input id="to" type="date" value={to} onChange={(e) => setTo(e.target.value)} />
          </div>
          <div className="flex flex-col gap-1">
            <Label htmlFor="direction">{t("history.direction")}</Label>
            <Select id="direction" value={direction} onChange={(e) => setDirection(e.target.value as "" | "In" | "Out")}>
              <option value="">{t("history.all")}</option>
              <option value="In">{t("history.in")}</option>
              <option value="Out">{t("history.out")}</option>
            </Select>
          </div>
        </div>

        {history.isError && <Alert tone="danger">{t("common.error")}</Alert>}
        {history.isPending && <p>{t("common.loading")}</p>}
        {history.isSuccess && rows.length === 0 && <p className="text-slate-500">{t("common.none")}</p>}

        {rows.length > 0 && (
          <div className="overflow-x-auto">
            <table className="w-full text-sm">
              <thead className="text-left text-slate-500">
                <tr>
                  <th className="py-2 pr-4 font-medium">{t("history.date")}</th>
                  <th className="py-2 pr-4 font-medium">{t("history.description")}</th>
                  <th className="py-2 pr-4 text-right font-medium">{t("history.amount")}</th>
                  <th className="py-2 text-right font-medium">{t("history.balanceAfter")}</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((r) => (
                  <tr key={r.id} className="border-t border-slate-100">
                    <td className="py-2 pr-4 whitespace-nowrap">{new Date(r.date).toLocaleString("en-IL")}</td>
                    <td className="py-2 pr-4">
                      {r.description}
                      {r.reference && <span className="block text-slate-500">{r.reference}</span>}
                    </td>
                    <td className={cn("py-2 pr-4 text-right tabular-nums", isNegative(r.amount) ? "text-red-700" : "text-emerald-700")}>
                      {formatMoney(r.amount, currency)}
                    </td>
                    <td className="py-2 text-right tabular-nums">{formatMoney(r.balanceAfter, currency)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {history.hasNextPage && (
          <Button variant="outline" onClick={() => void history.fetchNextPage()} disabled={history.isFetchingNextPage}>
            {t("common.loadMore")}
          </Button>
        )}
      </CardContent>
    </Card>
  );
}
