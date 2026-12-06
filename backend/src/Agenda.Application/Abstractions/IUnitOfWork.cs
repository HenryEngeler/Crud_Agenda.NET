namespace Agenda.Application.Abstractions;

public interface IUnitOfWork
{
    /// <summary>
    /// Persiste as mudanças. Implementações traduzem falha de concorrência otimista e
    /// violação de índice único em <see cref="Domain.Exceptions.ConflictException"/>.
    /// </summary>
    Task SaveChangesAsync(CancellationToken ct);
}
