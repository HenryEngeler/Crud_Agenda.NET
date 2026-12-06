using Agenda.Domain.Users;

namespace Agenda.Application.Abstractions;

public interface ITokenService
{
    (string AccessToken, DateTime ExpiresAt) Generate(User user);
}
