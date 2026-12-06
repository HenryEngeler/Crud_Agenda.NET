using Agenda.Application.Common.Validation;
using Agenda.Domain.ValueObjects;
using FluentValidation;
using Shouldly;

namespace Agenda.Application.Tests.Common;

public class ValueObjectRulesTests
{
    private sealed record Input(string? Phone);

    private sealed class InputValidator : AbstractValidator<Input>
    {
        public InputValidator() => RuleFor(x => x.Phone).MustSatisfy(v => PhoneNumber.Create(v));
    }

    private readonly InputValidator _validator = new();

    [Fact]
    public void Valor_valido_passa()
        => _validator.Validate(new Input("(11) 91234-5678")).IsValid.ShouldBeTrue();

    [Theory]
    [InlineData("123", "O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular).")]
    [InlineData(null, "O telefone é obrigatório.")]
    public void Valor_invalido_usa_mensagem_do_value_object(string? phone, string message)
    {
        var result = _validator.Validate(new Input(phone));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldHaveSingleItem().ErrorMessage.ShouldBe(message);
    }
}
