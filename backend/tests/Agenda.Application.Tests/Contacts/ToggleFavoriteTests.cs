using Agenda.Application.Contacts.ToggleFavorite;
using Agenda.Domain.Common;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class ToggleFavoriteTests
{
    private readonly ContactHandlerFixture _f = new();

    private ToggleFavoriteHandler Handler() => new(_f.Repo, _f.Uow, _f.Publisher, _f.CurrentUser, _f.Clock);

    [Fact]
    public async Task Inverte_favorito_e_publica_ContactFavoriteToggled()
    {
        var contact = _f.SeedContact();

        var dto = await Handler().Handle(new ToggleFavoriteCommand(contact.Id), CancellationToken.None);

        dto.IsFavorite.ShouldBeTrue();
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _f.Publisher.Received(1).PublishAsync(
            Arg.Is<IReadOnlyCollection<IDomainEvent>>(e => e.Single() is ContactFavoriteToggled), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Contato_de_outro_usuario_lanca_NotFound()
    {
        var contact = _f.SeedContact(userId: Guid.NewGuid());

        await Should.ThrowAsync<NotFoundException>(
            () => Handler().Handle(new ToggleFavoriteCommand(contact.Id), CancellationToken.None));

        contact.IsFavorite.ShouldBeFalse();
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
