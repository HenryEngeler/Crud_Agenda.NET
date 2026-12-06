using Agenda.Application.Contacts.Delete;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class DeleteContactTests
{
    private readonly ContactHandlerFixture _f = new();

    private DeleteContactHandler Handler() => new(_f.Repo, _f.Uow, _f.Publisher, _f.CurrentUser, _f.Clock);

    [Fact]
    public async Task Remove_salva_e_publica_ContactDeleted()
    {
        var contact = _f.SeedContact();

        await Handler().Handle(new DeleteContactCommand(contact.Id), CancellationToken.None);

        _f.Repo.Received(1).Remove(contact);
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _f.Publisher.Received(1).PublishAsync(
            Arg.Is<IReadOnlyCollection<IDomainEvent>>(e => e.Single() is ContactDeleted), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Contato_de_outro_usuario_lanca_NotFound_e_nao_remove()
    {
        var contact = _f.SeedContact(userId: Guid.NewGuid());

        await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new DeleteContactCommand(contact.Id), CancellationToken.None));

        _f.Repo.DidNotReceiveWithAnyArgs().Remove(default!);
    }
}
