using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using Shouldly;

namespace Agenda.Domain.Tests.ValueObjects;

public class EmailAddressTests
{
    [Theory]
    [InlineData("  Ana@Mail.COM ", "ana@mail.com")]
    [InlineData("joao.silva+tag@empresa.com.br", "joao.silva+tag@empresa.com.br")]
    public void Create_normaliza(string raw, string expected)
        => EmailAddress.Create(raw).Value.ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ana")]
    [InlineData("ana@")]
    [InlineData("ana@mail")]
    [InlineData("ana @mail.com")]
    [InlineData("a@b@c.com")]
    [InlineData("<ana@mail.com>")]
    [InlineData("mailto:ana@mail.com")]
    [InlineData("ana@mail.com;")]
    [InlineData("ana@mail.com.")]
    [InlineData("a@b..c")]
    [InlineData(".ana@mail.com")]
    [InlineData("ana..silva@mail.com")]
    [InlineData("\u200Bana@mail.com")]
    public void Create_rejeita_invalidos(string? raw)
        => Should.Throw<DomainValidationException>(() => EmailAddress.Create(raw))
                 .Field.ShouldBe("email");

    [Fact]
    public void Create_rejeita_mais_de_150_caracteres()
        => Should.Throw<DomainValidationException>(
            () => EmailAddress.Create(new string('a', 142) + "@mail.com")); // 151 caracteres

    [Fact]
    public void Create_aceita_exatamente_150_caracteres()
        => EmailAddress.Create(new string('a', 141) + "@mail.com").Value.Length.ShouldBe(150);
}
