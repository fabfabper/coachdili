using CoachDili.Domain.Common;
using Shouldly;

namespace CoachDili.Domain.Tests.Common;

public sealed class EmailTests
{
    [Theory]
    [InlineData("anna@example.ch")]
    [InlineData("anna.muster+training@sub.example.com")]
    public void Create_ValidAddress_Succeeds(string value)
    {
        var result = Email.Create(value);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Value.ShouldBe(value);
    }

    [Fact]
    public void Create_MixedCaseWithWhitespace_NormalizesToTrimmedLowerCase()
    {
        var result = Email.Create("  Anna.Muster@Example.CH ");

        result.Value.Value.ShouldBe("anna.muster@example.ch");
    }

    [Fact]
    public void Equals_AddressesDifferingOnlyInCase_AreEqual()
    {
        Email.Create("ANNA@example.ch").Value.ShouldBe(Email.Create("anna@EXAMPLE.ch").Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_Missing_FailsWithRequired(string? value)
    {
        Email.Create(value).Error.ShouldBe(EmailErrors.Required);
    }

    [Theory]
    [InlineData("anna")]
    [InlineData("anna@")]
    [InlineData("@example.ch")]
    [InlineData("anna@example")]
    [InlineData("anna muster@example.ch")]
    [InlineData("anna@@example.ch")]
    public void Create_MalformedAddress_FailsWithInvalid(string value)
    {
        Email.Create(value).Error.ShouldBe(EmailErrors.Invalid);
    }

    [Fact]
    public void Create_LongerThanMaxLength_FailsWithTooLong()
    {
        var value = new string('a', Email.MaxLength - "@example.ch".Length + 1) + "@example.ch";

        Email.Create(value).Error.ShouldBe(EmailErrors.TooLong);
    }

    [Fact]
    public void Create_ExactlyMaxLength_Succeeds()
    {
        var value = new string('a', Email.MaxLength - "@example.ch".Length) + "@example.ch";

        Email.Create(value).IsSuccess.ShouldBeTrue();
    }
}
