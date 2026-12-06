using Agenda.Application.Abstractions;
using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Queries;
using Agenda.Domain.Exceptions;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Contacts;

public class ContactQueriesTests
{
    private readonly ContactHandlerFixture _f = new();
    private readonly IContactQueries _queries = Substitute.For<IContactQueries>();

    private static ContactDto SampleDto(Guid id) =>
        new(id, "Ana Maria", "ana@mail.com", "11912345678", "(11) 91234-5678", false, ContactHandlerFixture.Now, null, 1u);

    [Fact]
    public async Task GetContacts_repassa_userId_e_query()
    {
        var query = new GetContactsQuery(Page: 2, PageSize: 5, Search: "ana", SortBy: "email", Descending: true);
        var expected = new PagedResult<ContactDto>([SampleDto(Guid.NewGuid())], 2, 5, 6);
        _queries.ListAsync(_f.UserId, query, Arg.Any<CancellationToken>()).Returns(expected);

        var result = await new GetContactsHandler(_queries, _f.CurrentUser).Handle(query, CancellationToken.None);

        result.ShouldBeSameAs(expected);
        result.TotalPages.ShouldBe(2);
    }

    [Fact]
    public async Task GetContactById_repassa_userId()
    {
        var id = Guid.NewGuid();
        _queries.GetByIdAsync(_f.UserId, id, Arg.Any<CancellationToken>()).Returns(SampleDto(id));

        var dto = await new GetContactByIdHandler(_queries, _f.CurrentUser).Handle(new GetContactByIdQuery(id), CancellationToken.None);

        dto.Id.ShouldBe(id);
    }

    [Fact]
    public async Task GetContactById_inexistente_lanca_NotFound()
        => await Should.ThrowAsync<NotFoundException>(() => new GetContactByIdHandler(_queries, _f.CurrentUser)
            .Handle(new GetContactByIdQuery(Guid.NewGuid()), CancellationToken.None));

    [Fact]
    public async Task GetContactHistory_repassa_userId_e_id()
    {
        var id = Guid.NewGuid();
        IReadOnlyList<ContactHistoryEntryDto> entries =
            [new(Guid.NewGuid(), "Created", "{}", ContactHandlerFixture.Now)];
        _queries.GetHistoryAsync(_f.UserId, id, Arg.Any<CancellationToken>()).Returns(entries);

        var result = await new GetContactHistoryHandler(_queries, _f.CurrentUser)
            .Handle(new GetContactHistoryQuery(id), CancellationToken.None);

        result.ShouldBeSameAs(entries);
    }
}

public class GetContactsValidatorTests
{
    private readonly GetContactsValidator _validator = new();

    [Theory]
    [InlineData(0, 10, "name", "Page")]
    [InlineData(1, 0, "name", "PageSize")]
    [InlineData(1, 51, "name", "PageSize")]
    [InlineData(1, 10, "phone", "SortBy")]
    [InlineData(100_001, 10, "name", "Page")]
    public void Parametros_invalidos(int page, int pageSize, string sortBy, string property)
        => _validator.Validate(new GetContactsQuery(page, pageSize, null, sortBy)).Errors
            .ShouldContain(e => e.PropertyName == property);

    [Theory]
    [InlineData(1, 50, "createdAt")]
    [InlineData(1, 10, "Email")]
    public void Parametros_validos(int page, int pageSize, string sortBy)
        => _validator.Validate(new GetContactsQuery(page, pageSize, null, sortBy)).IsValid.ShouldBeTrue();

    [Fact]
    public void Busca_com_mais_de_100_caracteres_e_invalida()
        => _validator.Validate(new GetContactsQuery(Search: new string('a', 101))).Errors
            .ShouldContain(e => e.PropertyName == "Search");
}
