using Bank.Domain.Accounts;

namespace Bank.UnitTests.Domain;

public class AccountNumberTests
{
    [Fact]
    public void Generated_numbers_are_valid_ten_digits_without_leading_zero()
    {
        for (var i = 0; i < 1_000; i++)
        {
            var number = AccountNumber.Generate();

            Assert.Equal(AccountNumber.Length, number.Length);
            Assert.NotEqual('0', number[0]);
            Assert.True(AccountNumber.IsValid(number), number);
        }
    }

    [Fact]
    public void Any_single_digit_typo_is_detected()
    {
        var number = AccountNumber.Generate();

        for (var position = 0; position < number.Length; position++)
        {
            var chars = number.ToCharArray();
            chars[position] = (char)('0' + ((chars[position] - '0' + 1) % 10));

            Assert.False(AccountNumber.IsValid(new string(chars)), $"typo at {position} not detected");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("12345678a0")]
    [InlineData("12345678901")]
    public void Rejects_malformed_numbers(string? value) =>
        Assert.False(AccountNumber.IsValid(value));

    [Fact]
    public void Mask_shows_only_last_four_digits() =>
        Assert.Equal("******7890", AccountNumber.Mask("1234567890"));
}
