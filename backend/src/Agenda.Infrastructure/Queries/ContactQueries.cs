using System.Text.RegularExpressions;
using Agenda.Application.Abstractions;
using Agenda.Application.Common.Models;
using Agenda.Application.Contacts;
using Agenda.Application.Contacts.Queries;
using Agenda.Domain.ValueObjects;
using Dapper;
using Npgsql;

namespace Agenda.Infrastructure.Queries;

/// <summary>
/// Lado de leitura do CQRS: SQL direto com Dapper, sem rastreamento do EF.
/// Toda entrada vira parâmetro; a coluna de ordenação vem de uma lista fixa.
/// </summary>
public sealed partial class ContactQueries(NpgsqlDataSource dataSource) : IContactQueries
{
    private const string SelectColumns = """
        SELECT id AS Id, name AS Name, email AS Email, phone AS Phone, is_favorite AS IsFavorite,
               created_at AS CreatedAt, updated_at AS UpdatedAt, xmin AS Version
        FROM contacts
        """;

    private const string SearchFilter = """
        (@Pattern IS NULL
         OR name ILIKE @Pattern ESCAPE '\'
         OR email ILIKE @Pattern ESCAPE '\'
         OR (@DigitsPattern IS NOT NULL AND phone LIKE @DigitsPattern))
        """;

    private static readonly Dictionary<string, string> SortColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = "name",
        ["email"] = "email",
        ["createdAt"] = "created_at",
    };

    public async Task<PagedResult<ContactDto>> ListAsync(Guid userId, GetContactsQuery query, CancellationToken ct)
    {
        var term = query.Search?.Trim();
        var phoneDigits = ExtractPhoneDigits(term);
        var sortColumn = SortColumns.GetValueOrDefault(query.SortBy, "name");
        var direction = query.Descending ? "DESC" : "ASC";

        var sql = $"""
            SELECT COUNT(*) FROM contacts WHERE user_id = @UserId AND {SearchFilter};

            {SelectColumns}
            WHERE user_id = @UserId AND {SearchFilter}
            ORDER BY is_favorite DESC, {sortColumn} {direction}, id
            LIMIT @PageSize OFFSET @Offset;
            """;

        var parameters = new
        {
            UserId = userId,
            Pattern = string.IsNullOrEmpty(term) ? null : $"%{EscapeLike(term)}%",
            DigitsPattern = phoneDigits is null ? null : $"%{phoneDigits}%",
            query.PageSize,
            Offset = (query.Page - 1) * query.PageSize,
        };

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));

        var total = await grid.ReadSingleAsync<int>();
        var rows = await grid.ReadAsync<ContactRow>();

        return new PagedResult<ContactDto>(rows.Select(r => r.ToDto()).ToList(), query.Page, query.PageSize, total);
    }

    public async Task<ContactDto?> GetByIdAsync(Guid userId, Guid contactId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var row = await connection.QuerySingleOrDefaultAsync<ContactRow>(new CommandDefinition(
            $"{SelectColumns} WHERE user_id = @UserId AND id = @ContactId",
            new { UserId = userId, ContactId = contactId },
            cancellationToken: ct));

        return row?.ToDto();
    }

    public async Task<IReadOnlyList<ContactHistoryEntryDto>> GetHistoryAsync(Guid userId, Guid contactId, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        var rows = await connection.QueryAsync<HistoryRow>(new CommandDefinition(
            """
            SELECT id AS Id, action AS Action, payload::text AS Payload, occurred_at AS OccurredAt
            FROM contact_audit_logs
            WHERE user_id = @UserId AND contact_id = @ContactId
            ORDER BY occurred_at, id
            """,
            new { UserId = userId, ContactId = contactId },
            cancellationToken: ct));

        return rows.Select(r => new ContactHistoryEntryDto(r.Id, r.Action, r.Payload, r.OccurredAt)).ToList();
    }

    /// <summary>
    /// Só busca por telefone quando o termo parece um telefone (dígitos e pontuação de telefone);
    /// assim "ana2@mail.com" não casa todo telefone com "2". Remove o DDI 55 de números colados completos.
    /// </summary>
    private static string? ExtractPhoneDigits(string? term)
    {
        if (string.IsNullOrEmpty(term) || !PhoneLike().IsMatch(term))
            return null;

        var digits = new string(term.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length > 11 && digits.StartsWith("55", StringComparison.Ordinal))
            digits = digits[2..];

        return digits.Length == 0 ? null : digits;
    }

    [GeneratedRegex(@"^[\d\s()+.\-]+$")]
    private static partial Regex PhoneLike();

    /// <summary>Faz % e _ (curingas do LIKE) serem tratados como texto literal.</summary>
    private static string EscapeLike(string value)
        => value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");

    private sealed class ContactRow
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = null!;
        public string Email { get; init; } = null!;
        public string Phone { get; init; } = null!;
        public bool IsFavorite { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public uint Version { get; init; }

        public ContactDto ToDto() => new(
            Id, Name, Email, Phone, PhoneNumber.Format(Phone), IsFavorite, CreatedAt, UpdatedAt, Version);
    }

    private sealed class HistoryRow
    {
        public Guid Id { get; init; }
        public string Action { get; init; } = null!;
        public string Payload { get; init; } = null!;
        public DateTime OccurredAt { get; init; }
    }
}
