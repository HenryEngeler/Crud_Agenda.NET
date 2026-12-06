using Agenda.Application.Common.Validation;
using Agenda.Domain.ValueObjects;
using FluentValidation;

namespace Agenda.Application.Auth.Register;

/// <summary>Regra U2: senha com no mínimo 8 caracteres, maiúscula, minúscula e dígito.</summary>
public sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public const int PasswordMinLength = 8;

    public RegisterUserValidator()
    {
        RuleFor(x => x.Name).MustSatisfy(v => PersonName.Create(v));
        RuleFor(x => x.Email).MustSatisfy(v => EmailAddress.Create(v));

        RuleFor(x => x.Password)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("A senha é obrigatória.")
            .MinimumLength(PasswordMinLength).WithMessage($"A senha deve ter no mínimo {PasswordMinLength} caracteres.")
            .Matches("[A-Z]").WithMessage("A senha deve conter ao menos uma letra maiúscula.")
            .Matches("[a-z]").WithMessage("A senha deve conter ao menos uma letra minúscula.")
            .Matches(@"\d").WithMessage("A senha deve conter ao menos um número.");
    }
}
