using Bank.Domain.Customers;

namespace Bank.UnitTests.Domain;

public class NameMaskingTests
{
    [Theory]
    [InlineData("Dan Levi", "Dan L***")]
    [InlineData("Anna Maria Cohen", "Anna C***")]
    [InlineData("Dan", "D***")]
    [InlineData("   ", "***")]
    public void Masks_display_names(string name, string expected) =>
        Assert.Equal(expected, NameMasking.Mask(name));
}
