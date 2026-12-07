using Agenda.Application.Abstractions;
using Agenda.Application.Common.Exceptions;
using Agenda.Domain.Contacts;
using Agenda.Domain.Exceptions;
using Agenda.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agenda.Infrastructure.Persistence;

/// <summary>
/// Confirma a transação e traduz erros do banco em regras de negócio: concorrência otimista (xmin)
/// e violação de índice único (corrida entre duas requisições que passaram pela pré-checagem).
/// </summary>
public sealed class UnitOfWork(AgendaDbContext db) : IUnitOfWork
{
    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";
    private const string ContactOwnerForeignKey = "fk_contacts_users_user_id";

    private static readonly Dictionary<string, string> UniqueIndexMessages = new()
    {
        [ContactConfiguration.UniqueEmailIndex] = "Você já possui um contato com este e-mail.",
        [ContactConfiguration.UniquePhoneIndex] = "Você já possui um contato com este telefone.",
        [UserConfiguration.UniqueEmailIndex] = "Já existe uma conta com este e-mail.",
    };

    /// <summary>Id do contato em conflito que já não existe no banco (excluído por outra operação), se houver.</summary>
    /// <remarks>
    /// Não usa o token da requisição: o conflito já aconteceu, e cancelar esta consulta curta
    /// transformaria um 404/409 em erro inesperado.
    /// </remarks>
    private static async Task<Guid?> DeletedContactAsync(DbUpdateConcurrencyException ex)
    {
        foreach (var entry in ex.Entries)
        {
            if (entry.Entity is Contact contact && await entry.GetDatabaseValuesAsync(CancellationToken.None) is null)
                return contact.Id;
        }

        return null;
    }

    public async Task SaveChangesAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            if (await DeletedContactAsync(ex) is { } deletedId)
                throw new NotFoundException("Contato", deletedId);

            throw new ConflictException("O contato foi alterado por outra operação. Recarregue e tente novamente.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: UniqueViolation } pg)
        {
            throw new ConflictException(
                pg.ConstraintName is not null && UniqueIndexMessages.TryGetValue(pg.ConstraintName, out var message)
                    ? message
                    : "Registro duplicado.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           { SqlState: ForeignKeyViolation, ConstraintName: ContactOwnerForeignKey })
        {
            // Token válido de um usuário que não existe mais (ex.: banco recriado): trata como sessão inválida.
            throw new AuthenticationFailedException("Sessão inválida ou expirada.");
        }
    }
}
