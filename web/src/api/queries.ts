import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiFetch } from "./client";
import type { Account, CreateTransferRequest, Limits, Page, Recipient, Transaction, Transfer } from "./types";

const qs = (params: Record<string, string | undefined | null>) => {
  const s = new URLSearchParams();
  Object.entries(params).forEach(([k, v]) => v && s.set(k, v));
  const text = s.toString();
  return text ? `?${text}` : "";
};

export const useAccounts = () =>
  useQuery({ queryKey: ["accounts"], queryFn: () => apiFetch<Account[]>("/api/v1/accounts") });

export const useAccount = (id: string) =>
  useQuery({ queryKey: ["accounts", id], queryFn: () => apiFetch<Account>(`/api/v1/accounts/${id}`) });

export type HistoryFilters = { from?: string; to?: string; direction?: "In" | "Out" };

export const useTransactions = (accountId: string, filters: HistoryFilters) =>
  useInfiniteQuery({
    queryKey: ["transactions", accountId, filters],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam }) =>
      apiFetch<Page<Transaction>>(
        `/api/v1/accounts/${accountId}/transactions${qs({ ...filters, cursor: pageParam })}`,
      ),
    getNextPageParam: (last) => last.nextCursor,
  });

export const useTransfers = (status?: string) =>
  useInfiniteQuery({
    queryKey: ["transfers", status],
    initialPageParam: null as string | null,
    queryFn: ({ pageParam }) => apiFetch<Page<Transfer>>(`/api/v1/transfers${qs({ status, cursor: pageParam })}`),
    getNextPageParam: (last) => last.nextCursor,
  });

export const useTransfer = (id: string) =>
  useQuery({ queryKey: ["transfers", "one", id], queryFn: () => apiFetch<Transfer>(`/api/v1/transfers/${id}`) });

export const useLimits = () =>
  useQuery({ queryKey: ["limits"], queryFn: () => apiFetch<Limits>("/api/v1/transfers/limits") });

export const lookupRecipient = (accountNumber: string) =>
  apiFetch<Recipient>(`/api/v1/recipients/lookup${qs({ accountNumber })}`);

/**
 * The caller supplies the idempotency key, so a retry of the same submit reuses it and
 * the server never moves money twice (E1, E16).
 */
export function useCreateTransfer() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ request, idempotencyKey }: { request: CreateTransferRequest; idempotencyKey: string }) =>
      apiFetch<Transfer>("/api/v1/transfers", {
        method: "POST",
        body: JSON.stringify(request),
        headers: { "Idempotency-Key": idempotencyKey },
      }),
    onSuccess: () => {
      // Balances, history, transfer list and limits all changed.
      void queryClient.invalidateQueries({ queryKey: ["accounts"] });
      void queryClient.invalidateQueries({ queryKey: ["transactions"] });
      void queryClient.invalidateQueries({ queryKey: ["transfers"] });
      void queryClient.invalidateQueries({ queryKey: ["limits"] });
    },
  });
}
