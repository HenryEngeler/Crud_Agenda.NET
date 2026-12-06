using Agenda.Application.Abstractions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using Agenda.Infrastructure.Security;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Security;

public class JwtTokenServiceTests
{
    private static readonly DateTime Now = DateTime.UtcNow;

    private static JwtOptions Options(string secret = "uma-chave-secreta-de-teste-com-32+bytes!") => new()
    {
        Issuer = "agenda-api",
        Audience = "agenda-web",
        Secret = secret,
        ExpirationMinutes = 60,
    };

    private sealed class FixedClock : IDateTimeProvider
    {
        public DateTime UtcNow => Now;
    }

    private static readonly User User =
        User.Create(PersonName.Create("Ana Maria"), EmailAddress.Create("ana@mail.com"), "HASH", Now);

    [Fact]
    public async Task Token_tem_claims_e_expiracao()
    {
        var options = Options();
        var (token, expiresAt) = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(options), new FixedClock()).Generate(User);

        expiresAt.ShouldBe(Now.AddMinutes(60));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, JwtTokenService.CreateValidationParameters(options));
        result.IsValid.ShouldBeTrue();
        result.Claims["sub"].ShouldBe(User.Id.ToString());
        result.Claims["email"].ShouldBe("ana@mail.com");
        result.Claims["name"].ShouldBe("Ana Maria");
        result.Claims.ShouldContainKey("jti");
    }

    [Fact]
    public async Task Token_assinado_com_outra_chave_e_invalido()
    {
        var (token, _) = new JwtTokenService(Microsoft.Extensions.Options.Options.Create(Options()), new FixedClock()).Generate(User);

        var other = Options(secret: "outra-chave-secreta-diferente-com-32+bytes");
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, JwtTokenService.CreateValidationParameters(other));

        result.IsValid.ShouldBeFalse();
    }
}
