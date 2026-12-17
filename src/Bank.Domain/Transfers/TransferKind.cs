namespace Bank.Domain.Transfers;

public enum TransferKind
{
    /// <summary>Both accounts belong to the same customer. Limited by balance only (D8).</summary>
    Own = 1,

    /// <summary>Destination belongs to another customer. Per-transfer and daily limits apply (D8).</summary>
    ThirdParty = 2,

    /// <summary>Sandbox onboarding credit from the bank equity account (D3).</summary>
    OpeningDeposit = 3,
}
