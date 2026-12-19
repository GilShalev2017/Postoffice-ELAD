import { z } from "zod";
import { isValidAccountNumber } from "./accountNumber";

// Our strict Content Security Policy forbids eval / new Function; tell zod not to probe for it.
z.config({ jitless: true });

/** Mirrors the API's format rules; the API remains the authority (RULE-01, RULE-10). */
export const transferFormSchema = z.object({
  sourceAccountId: z.string().min(1, "validation.sourceRequired"),
  destinationAccountNumber: z
    .string()
    .trim()
    .refine(isValidAccountNumber, "validation.accountNumber"),
  amount: z
    .string()
    .trim()
    .regex(/^\d+(\.\d{1,2})?$/, "validation.amountFormat")
    .refine((v) => Number(v) > 0, "validation.amountPositive"),
  reference: z.string().max(140, "validation.referenceLength").optional(),
});

export type TransferForm = z.infer<typeof transferFormSchema>;
