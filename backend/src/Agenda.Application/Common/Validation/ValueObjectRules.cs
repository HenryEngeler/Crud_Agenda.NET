using Agenda.Domain.Exceptions;
using FluentValidation;

namespace Agenda.Application.Common.Validation;

public static class ValueObjectRules
{
    /// <summary>
    /// Valida o campo com a própria fábrica do value object, para que a regra exista em um só lugar (o domínio).
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, string?> MustSatisfy<T>(
        this IRuleBuilder<T, string?> rule, Action<string?> factory)
        => rule.Custom((value, context) =>
        {
            try
            {
                factory(value);
            }
            catch (DomainValidationException ex)
            {
                context.AddFailure(ex.Message);
            }
        });
}
