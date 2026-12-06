using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using Shouldly;

namespace Agenda.Domain.Tests.ValueObjects;

public class PersonNameTests
{
    [Theory]
    [InlineData("  Ana   Maria  ", "Ana Maria")]
    [InlineData("José D'Ávila", "José D'Ávila")]
    [InlineData("Ana-Maria", "Ana-Maria")]
    public void Create_normaliza_e_aceita_nomes_validos(string raw, string expected)
        => PersonName.Create(raw).Value.ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Al")]
    [InlineData("João2")]
    [InlineData("Ana@")]
    [InlineData("-Ana")]
    public void Create_rejeita_nomes_invalidos(string? raw)
        => Should.Throw<DomainValidationException>(() => PersonName.Create(raw))
                 .Field.ShouldBe("name");

    [Fact]
    public void Create_rejeita_mais_de_100_caracteres()
        => Should.Throw<DomainValidationException>(() => PersonName.Create(new string('a', 101)));

    [Fact]
    public void Create_aceita_exatamente_100_caracteres()
        => PersonName.Create(new string('a', 100)).Value.Length.ShouldBe(100);

    [Theory]
    [InlineData("José D\u2019Ávila", "José D'Ávila")]   // apóstrofo tipográfico (iOS/macOS)
    [InlineData("José D\u02BCÁvila", "José D'Ávila")]   // modifier letter apostrophe
    [InlineData("Jose\u0301", "José")]                   // é decomposto (NFD, comum ao colar)
    public void Create_normaliza_variantes_unicode(string raw, string expected)
        => PersonName.Create(raw).Value.ShouldBe(expected);

    [Fact]
    public void Igualdade_por_valor()
        => PersonName.Create("Ana Maria").ShouldBe(PersonName.Create(" Ana  Maria "));
}
