/** Same Luhn check digit rule as the API (Domain/AccountNumber.cs), so typos are caught before any lookup. */
export function isValidAccountNumber(value: string): boolean {
  if (!/^\d{10}$/.test(value)) return false;
  return computeCheckDigit(value.slice(0, 9)) === Number(value[9]);
}

export function computeCheckDigit(body: string): number {
  let sum = 0;
  let double = true; // the digit next to the check digit is doubled
  for (let i = body.length - 1; i >= 0; i--) {
    let n = Number(body[i]);
    if (double) {
      n *= 2;
      if (n > 9) n -= 9;
    }
    sum += n;
    double = !double;
  }
  return (10 - (sum % 10)) % 10;
}
