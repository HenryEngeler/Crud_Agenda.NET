using Agenda.Application.Contacts.Create;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class CreateContactTests
{
    private readonly ContactHandlerFixture _f = new();

    private CreateContactHandler Handler() => new(_f.Repo, _f.Uow, _f.Publisher, _f.CurrentUser, _f.Clock);

    private static CreateContactCommand ValidCommand(string email = "ana@mail.com", string phone = "(11) 91234-5678")
        => new("Ana Maria", email, phone, IsFavorite: true);

    [Fact]
    public async Task Cria_salva_publica_e_retorna_dto()
    {
        var dto = await Handler().Handle(ValidCommand(), CancellationToken.None);

        _f.Repo.Received(1).Add(Arg.Is<Contact>(c => c.UserId == _f.UserId && c.IsFavorite));
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _f.Publisher.Received(1).PublishAsync(
            Arg.Is<IReadOnlyCollection<IDomainEvent>>(e => e.Single() is ContactCreated),
            Arg.Any<CancellationToken>());
        dto.CreatedAt.ShouldBe(ContactHandlerFixture.Now);
        dto.PhoneFormatted.ShouldBe("(11) 91234-5678");
    }

    [Fact]
    public async Task Email_duplicado_normalizado_lanca_Conflict()
    {
        _f.Repo.EmailInUseAsync(_f.UserId, EmailAddress.Create("ana@mail.com"), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var ex = await Should.ThrowAsync<ConflictException>(
            () => Handler().Handle(ValidCommand(email: " ANA@Mail.com "), CancellationToken.None));

        ex.Message.ShouldBe("Você já possui um contato com este e-mail.");
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Telefone_duplicado_lanca_Conflict()
    {
        _f.Repo.PhoneInUseAsync(_f.UserId, PhoneNumber.Create("11912345678"), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var ex = await Should.ThrowAsync<ConflictException>(
            () => Handler().Handle(ValidCommand(phone: "(11) 91234-5678"), CancellationToken.None));

        ex.Message.ShouldBe("Você já possui um contato com este telefone.");
        _f.Repo.DidNotReceiveWithAnyArgs().Add(default!);
    }

    [Fact]
    public async Task Publicacao_apos_commit_ignora_cancelamento_da_request()
    {
        using var cts = new CancellationTokenSource();
        _f.Uow.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(_ => { cts.Cancel(); return Task.CompletedTask; });

        await Handler().Handle(ValidCommand(), cts.Token);

        await _f.Publisher.Received(1).PublishAsync(Arg.Any<IReadOnlyCollection<IDomainEvent>>(), CancellationToken.None);
    }

    [Fact]
    public async Task Falha_ao_salvar_nao_publica()
    {
        _f.Uow.SaveChangesAsync(Arg.Any<CancellationToken>()).ThrowsAsync(new ConflictException("conflito"));

        await Should.ThrowAsync<ConflictException>(() => Handler().Handle(ValidCommand(), CancellationToken.None));

        await _f.Publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default);
    }
}

public class CreateContactValidatorTests
{
    [Fact]
    public void Campos_invalidos_geram_erros_por_campo()
    {
        var result = new CreateContactValidator().Validate(new CreateContactCommand("Al", "x", "1", false));

        result.Errors.Select(e => e.PropertyName).Distinct()
            .ShouldBe(["Name", "Email", "Phone"], ignoreOrder: true);
    }

    [Fact]
    public void Comando_valido_passa()
        => new CreateContactValidator().Validate(new CreateContactCommand("Ana Maria", "ana@mail.com", "11912345678", false))
            .IsValid.ShouldBeTrue();
}
