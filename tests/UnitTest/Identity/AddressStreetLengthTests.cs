using AwesomeAssertions;
using Knock.Identity.Api.Modules.Addresses.Dtos;
using Knock.Identity.Api.Modules.Addresses.Services;
using Knock.Identity.Api.Modules.Addresses.Validators;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>KNOCK-266: <c>calleNumero</c> tiene tope (la spec 040 solo fijaba el mínimo de 8): límite exacto, límite más uno, vacío y solo espacios.</summary>
public class AddressStreetLengthTests
{
    private static readonly CreateAddressRequestValidator _create = new();
    private static readonly UpdateAddressRequestValidator _update = new();
    private static readonly string _unique = new string('Q', 20) + "-valor-unico-6b1d";

    [Fact]
    public void StreetAtTheMaximum_IsAccepted()
    {
        var street = new string('a', AddressRules.StreetMaxLength);

        _create.Validate(new CreateAddressRequest(street, "Centro")).IsValid.Should().BeTrue();
        _update.Validate(new UpdateAddressRequest(street)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void StreetOneOverTheMaximum_IsRejectedWithoutEchoingIt()
    {
        var street = new string('a', AddressRules.StreetMaxLength - _unique.Length + 1) + _unique;

        var created = _create.Validate(new CreateAddressRequest(street, "Centro"));
        var updated = _update.Validate(new UpdateAddressRequest(street));

        created.Errors.Select(e => e.PropertyName).Should().Contain("CalleNumero");
        updated.Errors.Select(e => e.PropertyName).Should().Contain("CalleNumero");
        created.Errors.Concat(updated.Errors).Should().OnlyContain(e => !e.ErrorMessage.Contains(_unique, StringComparison.Ordinal));
    }

    [Fact]
    public void StreetWithSurroundingSpaces_CountsTrimmedLength()
    {
        var street = "  " + new string('a', AddressRules.StreetMaxLength) + "  ";

        _create.Validate(new CreateAddressRequest(street, "Centro")).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("          ")]
    [InlineData("1234567")]
    public void EmptyBlankOrTooShortStreet_IsRejected(string street) =>
        _create.Validate(new CreateAddressRequest(street, "Centro")).Errors.Select(e => e.PropertyName).Should().Contain("CalleNumero");

    [Theory]
    [InlineData("Calle 5 de Mayo 123\0")]
    [InlineData("Calle 5 de Mayo 123\u001B")]
    public void StreetWithControlCharacters_IsRejected(string street) =>
        _create.Validate(new CreateAddressRequest(street, "Centro")).Errors.Select(e => e.PropertyName).Should().Contain("CalleNumero");
}
