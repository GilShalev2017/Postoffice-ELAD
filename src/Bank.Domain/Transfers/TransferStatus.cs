namespace Bank.Domain.Transfers;

public enum TransferStatus
{
    /// <summary>Reserved for asynchronous processing; never persisted in the MVP (D6).</summary>
    Pending = 1,
    Completed = 2,
    Rejected = 3,
}
