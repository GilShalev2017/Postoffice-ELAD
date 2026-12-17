/**
 * Amounts arrive from the API as strings ("1500.00") and are only formatted here, never
 * used for arithmetic in the browser (AD4).
 */
export function formatMoney(amount: string, currency: string): string {
  return new Intl.NumberFormat("en-IL", { style: "currency", currency }).format(Number(amount));
}

/** "-300.00" -> true. */
export function isNegative(amount: string): boolean {
  return amount.trim().startsWith("-");
}
