import { describe, expect, it } from "vitest";
import { formatMoney, isNegative } from "./money";

describe("money formatting", () => {
  it("formats API amount strings as currency", () => {
    expect(formatMoney("1500.00", "ILS")).toContain("1,500.00");
  });

  it("detects negative amounts from the string", () => {
    expect(isNegative("-300.00")).toBe(true);
    expect(isNegative("300.00")).toBe(false);
  });
});
