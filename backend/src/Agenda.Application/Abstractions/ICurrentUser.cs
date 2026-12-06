namespace Agenda.Application.Abstractions;

public interface ICurrentUser
{
    /// <summary>Id do usuário autenticado. Lança <see cref="Common.Exceptions.AuthenticationFailedException"/> se não houver.</summary>
    Guid UserId { get; }
}
