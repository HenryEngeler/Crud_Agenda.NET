using Agenda.Application.Abstractions;
using Agenda.Application.Common.Exceptions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Agenda.Api.Auth;

/// <summary>Usuário autenticado, lido do claim <c>sub</c> do JWT.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id)
            ? id
            : throw new AuthenticationFailedException("Sessão inválida ou expirada.");
}
