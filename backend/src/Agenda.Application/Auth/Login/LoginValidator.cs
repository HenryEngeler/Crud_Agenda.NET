using FluentValidation;

namespace Agenda.Application.Auth.Login;

/// <summary>Só exige preenchimento: o formato do e-mail não é validado para não diferenciar respostas (U4).</summary>
public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("O e-mail é obrigatório.");
        RuleFor(x => x.Password).NotEmpty().WithMessage("A senha é obrigatória.");
    }
}
