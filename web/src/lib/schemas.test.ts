import { describe, expect, it } from "vitest";
import { transferFormSchema } from "./schemas";

const valid = { sourceAccountId: "a", destinationAccountNumber: "9000000001", amount: "150.50", reference: "Rent" };
const errorFor = (input: object) => transferFormSchema.safeParse({ ...valid, ...input }).error?.issues[0]?.message;

describe("transfer form rules (mirror of RULE-01, RULE-10)", () => {
  it("accepts a valid transfer", () => {
    expect(transferFormSchema.safeParse(valid).success).toBe(true);
  });

  it.each(["0.001", "10.005", "abc", "-5", "1,000"])("rejects amount %s", (amount) => {
    expect(errorFor({ amount })).toBe("validation.amountFormat");
  });

  it("rejects zero", () => {
    expect(errorFor({ amount: "0" })).toBe("validation.amountPositive");
  });

  it("rejects an account number with a bad check digit", () => {
    expect(errorFor({ destinationAccountNumber: "9000000002" })).toBe("validation.accountNumber");
  });

  it("rejects a reference over 140 characters", () => {
    expect(errorFor({ reference: "x".repeat(141) })).toBe("validation.referenceLength");
  });
});
