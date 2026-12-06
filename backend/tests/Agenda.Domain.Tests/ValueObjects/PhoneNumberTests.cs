using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using Shouldly;

namespace Agenda.Domain.Tests.ValueObjects;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("(11) 91234-5678", "11912345678", "(11) 91234-5678")]
    [InlineData("1133334444", "1133334444", "(11) 3333-4444")]
    [InlineData("+55 (21) 98888-7777", "21988887777", "(21) 98888-7777")]
    [InlineData("55 21 3333-4444", "2133334444", "(21) 3333-4444")]
    public void Create_normaliza_e_formata(string raw, string digits, string formatted)
    {
        var phone = PhoneNumber.Create(raw);
        phone.Value.ShouldBe(digits);
        phone.Formatted.ShouldBe(formatted);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("123456789")]     // 9 dígitos
    [InlineData("119123456789")]  // 12 dígitos sem 55
    [InlineData("0912345678")]    // DDD < 11
    [InlineData("2012345678")]    // DDD termina em 0
    [InlineData("11812345678")]   // celular sem 9
    public void Create_rejeita_invalidos(string? raw)
        => Should.Throw<DomainValidationException>(() => PhoneNumber.Create(raw))
                 .Field.ShouldBe("phone");

    [Theory]
    [InlineData("11912345678", "(11) 91234-5678")]
    [InlineData("1133334444", "(11) 3333-4444")]
    public void Format_formata_digitos_vindos_do_banco(string digits, string expected)
        => PhoneNumber.Format(digits).ShouldBe(expected);
}
