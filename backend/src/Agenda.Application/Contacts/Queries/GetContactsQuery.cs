using Agenda.Application.Common.Models;
using MediatR;

namespace Agenda.Application.Contacts.Queries;

/// <summary>Listagem paginada (C9). Favoritos vêm sempre primeiro (C6), depois a ordenação pedida.</summary>
public sealed record GetContactsQuery(
    int Page = 1,
    int PageSize = 10,
    string? Search = null,
    string SortBy = "name",
    bool Descending = false) : IRequest<PagedResult<ContactDto>>
{
    public const int MaxPage = 100_000;
    public const int MaxPageSize = 50;
    public const int MaxSearchLength = 100;

    public static readonly IReadOnlySet<string> AllowedSortFields =
        new HashSet<string>(["name", "email", "createdAt"], StringComparer.OrdinalIgnoreCase);
}
