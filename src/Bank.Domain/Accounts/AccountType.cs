namespace Bank.Domain.Accounts;

public enum AccountType
{
    Checking = 1,
    Savings = 2,

    /// <summary>Bank-owned account (e.g. bank equity) that funds opening deposits.</summary>
    System = 99,
}
