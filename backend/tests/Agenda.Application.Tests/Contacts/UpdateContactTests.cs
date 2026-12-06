using Agenda.Application.Contacts.Update;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using Agenda.Domain.ValueObjects;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class UpdateContactTests
{
    private readonly ContactHandlerFixture _f = new();

    private UpdateContactHandler Handler() => new(_f.Repo, _f.Uow, _f.Publisher, _f.CurrentUser, _f.Clock);

    [Fact]
    public async Task Atualiza_define_versao_esperada_salva_e_publica()
    {
        var contact = _f.SeedContact();

        var dto = await Handler().Handle(
            new UpdateContactCommand(contact.Id, "Outro Nome", "ana@mail.com", "11912345678", 7u), CancellationToken.None);

        dto.Name.ShouldBe("Outro Nome");
        _f.Repo.Received(1).SetExpectedVersion(contact, 7u);
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _f.Publisher.Received(1).PublishAsync(
            Arg.Is<IReadOnlyCollection<IDomainEvent>>(e => e.Single() is ContactUpdated), Arg.Any<CancellationToken>());
        contact.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task Mantendo_proprio_email_e_telefone_exclui_o_proprio_contato_da_checagem()
    {
        var contact = _f.SeedContact();

        await Handler().Handle(
            new UpdateContactCommand(contact.Id, "Outro Nome", "ana@mail.com", "11912345678", 1u), CancellationToken.None);

        await _f.Repo.Received(1).EmailInUseAsync(_f.UserId, contact.Email, contact.Id, Arg.Any<CancellationToken>());
        await _f.Repo.Received(1).PhoneInUseAsync(_f.UserId, contact.Phone, contact.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Email_de_outro_contato_lanca_Conflict()
    {
        var contact = _f.SeedContact();
        _f.Repo.EmailInUseAsync(_f.UserId, EmailAddress.Create("bia@mail.com"), contact.Id, Arg.Any<CancellationToken>())
            .Returns(true);

        await Should.ThrowAsync<ConflictException>(() => Handler().Handle(
            new UpdateContactCommand(contact.Id, "Ana Maria", "BIA@mail.com", "11912345678", 1u), CancellationToken.None));

        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Contato_de_outro_usuario_lanca_NotFound_e_nao_salva()
    {
        var contact = _f.SeedContact(userId: Guid.NewGuid());

        await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(
            new UpdateContactCommand(contact.Id, "Outro Nome", "ana@mail.com", "11912345678", 1u), CancellationToken.None));

        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        contact.Name.Value.ShouldBe("Ana Maria");
    }

    [Fact]
    public async Task Contato_inexistente_lanca_NotFound()
        => await Should.ThrowAsync<NotFoundException>(() => Handler().Handle(
            new UpdateContactCommand(Guid.NewGuid(), "Ana Maria", "ana@mail.com", "11912345678", 1u), CancellationToken.None));

    [Fact]
    public async Task Sem_mudancas_salva_mas_nao_publica_evento()
    {
        var contact = _f.SeedContact();

        await Handler().Handle(
            new UpdateContactCommand(contact.Id, "Ana Maria", "ana@mail.com", "11912345678", 1u), CancellationToken.None);

        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _f.Publisher.DidNotReceiveWithAnyArgs().PublishAsync(default!, default);
    }
}
