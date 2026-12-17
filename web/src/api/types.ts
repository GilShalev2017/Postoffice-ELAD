// Shapes returned by the API (architecture section 6). Amounts are decimal strings.
// Can be regenerated from the live OpenAPI document with: npm run gen:api

export type Account = {
  id: string;
  accountNumber: string;
  maskedNumber: string;
  type: "Checking" | "Savings" | "System";
  currency: string;
  status: "Active" | "Frozen" | "Closed";
  balance: string;
};

export type Page<T> = { items: T[]; nextCursor: string | null };

export type Transaction = {
  id: number;
  date: string;
  description: string;
  amount: string;
  balanceAfter: string;
  reference: string | null;
  transferId: string;
};

export type TransferStatus = "Pending" | "Completed" | "Rejected";

export type Transfer = {
  id: string;
  direction: "Sent" | "Received";
  kind: "Own" | "ThirdParty" | "OpeningDeposit";
  status: TransferStatus;
  rejectionCode: string | null;
  amount: string;
  currency: string;
  reference: string | null;
  sourceAccountId: string | null;
  sourceMaskedNumber: string;
  destinationMaskedNumber: string | null;
  destinationMaskedName: string | null;
  createdAt: string;
  completedAt: string | null;
};

export type Limits = {
  perTransfer: string;
  dailyLimit: string;
  usedToday: string;
  remainingToday: string;
  currency: string;
};

export type Recipient = { maskedName: string; currency: string };

export type CreateTransferRequest = {
  sourceAccountId: string;
  destinationAccountNumber: string;
  amount: string;
  currency: string;
  reference?: string;
};

export type ProblemDetails = {
  title?: string;
  status?: number;
  detail?: string;
  code?: string;
  errors?: Record<string, string[]>;
};
