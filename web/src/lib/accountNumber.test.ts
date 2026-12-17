import { describe, expect, it } from "vitest";
import { computeCheckDigit, isValidAccountNumber } from "./accountNumber";

describe("account number check digit (same rule as the API)", () => {
  it("accepts the seeded equity number 9000000001", () => {
    expect(isValidAccountNumber("9000000001")).toBe(true);
  });

  it("matches the API's Luhn computation", () => {
    expect(computeCheckDigit("900000000")).toBe(1);
  });

  it("detects every single-digit typo", () => {
    const valid = "9000000001";
    for (let i = 0; i < valid.length; i++) {
      const typo = valid.slice(0, i) + String((Number(valid[i]) + 1) % 10) + valid.slice(i + 1);
      expect(isValidAccountNumber(typo)).toBe(false);
    }
  });

  it.each(["", "12345", "12345678a0", "12345678901"])("rejects malformed %s", (value) => {
    expect(isValidAccountNumber(value)).toBe(false);
  });
});
