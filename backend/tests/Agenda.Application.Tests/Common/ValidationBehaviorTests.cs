using Agenda.Application.Common.Behaviors;
using Agenda.Application.Common.Exceptions;
using FluentValidation;
using MediatR;
using Shouldly;

namespace Agenda.Application.Tests.Common;

public class ValidationBehaviorTests
{
    public sealed record Ping(string? Name) : IRequest<string>;

    private sealed class PingValidator : AbstractValidator<Ping>
    {
        public PingValidator()
        {
            RuleFor(x => x.Name).NotEmpty().WithMessage("Nome obrigatório.")
                .MinimumLength(3).WithMessage("Nome curto.");
        }
    }

    [Fact]
    public async Task Sem_erros_chama_o_next()
    {
        var behavior = new ValidationBehavior<Ping, string>([new PingValidator()]);

        var result = await behavior.Handle(new Ping("Ana"), _ => Task.FromResult("ok"), CancellationToken.None);

        result.ShouldBe("ok");
    }

    [Fact]
    public async Task Com_erros_lanca_RequestValidationException_sem_chamar_next()
    {
        var behavior = new ValidationBehavior<Ping, string>([new PingValidator()]);
        var nextCalled = false;

        var ex = await Should.ThrowAsync<RequestValidationException>(() => behavior.Handle(
            new Ping("A"), _ => { nextCalled = true; return Task.FromResult("ok"); }, CancellationToken.None));

        ex.Errors.ShouldContainKey("name");
        ex.Errors["name"].ShouldContain("Nome curto.");
        nextCalled.ShouldBeFalse();
    }

    [Fact]
    public async Task Sem_validators_chama_o_next()
    {
        var behavior = new ValidationBehavior<Ping, string>([]);

        var result = await behavior.Handle(new Ping(null), _ => Task.FromResult("ok"), CancellationToken.None);

        result.ShouldBe("ok");
    }
}
