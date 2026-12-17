import { zodResolver } from "@hookform/resolvers/zod";
import { useState } from "react";
import { useForm } from "react-hook-form";
import { useTranslation } from "react-i18next";
import { Link } from "react-router";
import { ApiError } from "../api/client";
import { lookupRecipient, useAccounts, useCreateTransfer, useLimits } from "../api/queries";
import type { Recipient, Transfer } from "../api/types";
import { Button, buttonVariants } from "../components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "../components/ui/card";
import { Alert } from "../components/ui/feedback";
import { FieldError, Input, Label, Select } from "../components/ui/form";
import { formatMoney } from "../lib/money";
import { type TransferForm, transferFormSchema } from "../lib/schemas";

type Step =
  | { name: "details" }
  | { name: "confirm"; form: TransferForm; recipient: Recipient; idempotencyKey: string }
  | { name: "done"; transfer: Transfer };

/**
 * Three steps: details -> recipient check (D7) -> confirm. One idempotency key is created when
 * the confirm step opens and reused for every retry of that submit; editing creates a new one (E1, E16).
 */
export function NewTransferPage() {
  const { t } = useTranslation();
  const accounts = useAccounts();
  const limits = useLimits();
  const createTransfer = useCreateTransfer();
  const [step, setStep] = useState<Step>({ name: "details" });
  const [lookupError, setLookupError] = useState<string | null>(null);

  const form = useForm<TransferForm>({
    resolver: zodResolver(transferFormSchema),
    defaultValues: { sourceAccountId: "", destinationAccountNumber: "", amount: "", reference: "" },
  });
  const { register, handleSubmit, formState, setValue, watch } = form;
  const errorText = (key?: string) => (key ? t(key) : undefined);

  const source = accounts.data?.find((a) => a.id === watch("sourceAccountId"));
  const ownTargets = accounts.data?.filter((a) => a.id !== source?.id) ?? [];

  const onContinue = handleSubmit(async (values) => {
    setLookupError(null);
    try {
      const recipient = await lookupRecipient(values.destinationAccountNumber);
      if (source && recipient.currency !== source.currency) {
        setLookupError(t("newTransfer.currencyMismatch", { currency: recipient.currency }));
        return;
      }
      setStep({ name: "confirm", form: values, recipient, idempotencyKey: crypto.randomUUID() });
    } catch (error) {
      setLookupError(error instanceof ApiError && error.status === 404 ? t("newTransfer.recipientNotFound") : t("common.error"));
    }
  });

  const onSend = () => {
    if (step.name !== "confirm" || !source) return;
    createTransfer.mutate(
      {
        idempotencyKey: step.idempotencyKey,
        request: {
          sourceAccountId: step.form.sourceAccountId,
          destinationAccountNumber: step.form.destinationAccountNumber,
          amount: step.form.amount,
          currency: source.currency,
          reference: step.form.reference || undefined,
        },
      },
      { onSuccess: (transfer) => setStep({ name: "done", transfer }) },
    );
  };

  if (accounts.isPending) return <p>{t("common.loading")}</p>;
  if (accounts.isError) return <Alert tone="danger">{t("common.error")}</Alert>;

  if (step.name === "done") {
    const tr = step.transfer;
    return (
      <Card className="max-w-xl">
        <CardContent className="flex flex-col gap-4 pt-5">
          <Alert tone={tr.status === "Completed" ? "success" : "danger"}>
            {tr.status === "Completed"
              ? t("newTransfer.doneCompleted")
              : t("newTransfer.doneRejected", { reason: t(`rejection.${tr.rejectionCode}`) })}
          </Alert>
          <div className="flex gap-2">
            <Link to={`/transfers/${tr.id}`} className={buttonVariants({ variant: "outline" })}>{t("newTransfer.viewDetails")}</Link>
            <Button
              variant="ghost"
              onClick={() => {
                form.reset();
                createTransfer.reset();
                setStep({ name: "details" });
              }}
            >
              {t("newTransfer.another")}
            </Button>
          </div>
        </CardContent>
      </Card>
    );
  }

  if (step.name === "confirm") {
    return (
      <Card className="max-w-xl">
        <CardHeader>
          <CardTitle>{t("newTransfer.confirmTitle")}</CardTitle>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <dl className="grid grid-cols-[auto_1fr] gap-x-6 gap-y-2 text-sm">
            <dt className="text-slate-500">{t("newTransfer.from")}</dt>
            <dd>{source && `${t(`accounts.type.${source.type}`)} ${source.maskedNumber}`}</dd>
            <dt className="text-slate-500">{t("newTransfer.recipient")}</dt>
            <dd>{step.recipient.maskedName} · <span className="font-mono">{step.form.destinationAccountNumber}</span></dd>
            <dt className="text-slate-500">{t("newTransfer.amount")}</dt>
            <dd className="font-semibold">{formatMoney(step.form.amount, step.recipient.currency)}</dd>
            {step.form.reference && (
              <>
                <dt className="text-slate-500">{t("transfers.reference")}</dt>
                <dd>{step.form.reference}</dd>
              </>
            )}
          </dl>
          {createTransfer.isError && <Alert tone="danger">{t("common.error")}</Alert>}
          <div className="flex gap-2">
            <Button onClick={onSend} disabled={createTransfer.isPending}>
              {createTransfer.isPending ? t("newTransfer.sending") : t("newTransfer.send")}
            </Button>
            <Button variant="ghost" onClick={() => setStep({ name: "details" })} disabled={createTransfer.isPending}>
              {t("newTransfer.edit")}
            </Button>
          </div>
        </CardContent>
      </Card>
    );
  }

  return (
    <Card className="max-w-xl">
      <CardHeader>
        <CardTitle>{t("newTransfer.title")}</CardTitle>
        {limits.data && (
          <p className="text-sm text-slate-500">
            {t("newTransfer.remaining", { amount: formatMoney(limits.data.remainingToday, limits.data.currency) })}
          </p>
        )}
      </CardHeader>
      <CardContent>
        <form onSubmit={onContinue} noValidate className="flex flex-col gap-4">
          <div className="flex flex-col gap-1">
            <Label htmlFor="sourceAccountId">{t("newTransfer.from")}</Label>
            <Select id="sourceAccountId" aria-invalid={!!formState.errors.sourceAccountId} aria-describedby="source-error" {...register("sourceAccountId")}>
              <option value="">—</option>
              {accounts.data.map((a) => (
                <option key={a.id} value={a.id}>
                  {t(`accounts.type.${a.type}`)} {a.maskedNumber} · {formatMoney(a.balance, a.currency)}
                </option>
              ))}
            </Select>
            <FieldError id="source-error" message={errorText(formState.errors.sourceAccountId?.message)} />
          </div>

          {ownTargets.length > 0 && (
            <div className="flex flex-col gap-1">
              <Label htmlFor="ownTarget">{t("newTransfer.toOwn")}</Label>
              <Select
                id="ownTarget"
                defaultValue=""
                onChange={(e) => e.target.value && setValue("destinationAccountNumber", e.target.value, { shouldValidate: true })}
              >
                <option value="">—</option>
                {ownTargets.map((a) => (
                  <option key={a.id} value={a.accountNumber}>{t(`accounts.type.${a.type}`)} {a.maskedNumber}</option>
                ))}
              </Select>
            </div>
          )}

          <div className="flex flex-col gap-1">
            <Label htmlFor="destinationAccountNumber">{t("newTransfer.toNumber")}</Label>
            <Input
              id="destinationAccountNumber"
              inputMode="numeric"
              autoComplete="off"
              aria-invalid={!!formState.errors.destinationAccountNumber}
              aria-describedby="destination-error"
              {...register("destinationAccountNumber")}
            />
            <FieldError id="destination-error" message={errorText(formState.errors.destinationAccountNumber?.message)} />
          </div>

          <div className="flex flex-col gap-1">
            <Label htmlFor="amount">{t("newTransfer.amount")}</Label>
            <Input id="amount" inputMode="decimal" aria-invalid={!!formState.errors.amount} aria-describedby="amount-error" {...register("amount")} />
            <FieldError id="amount-error" message={errorText(formState.errors.amount?.message)} />
          </div>

          <div className="flex flex-col gap-1">
            <Label htmlFor="reference">{t("newTransfer.reference")}</Label>
            <Input id="reference" maxLength={140} aria-invalid={!!formState.errors.reference} aria-describedby="reference-error" {...register("reference")} />
            <FieldError id="reference-error" message={errorText(formState.errors.reference?.message)} />
          </div>

          {lookupError && <Alert tone="danger">{lookupError}</Alert>}
          <Button type="submit" disabled={formState.isSubmitting} className="self-start">
            {formState.isSubmitting ? t("newTransfer.checkRecipient") : t("newTransfer.continue")}
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}
