namespace Agenda.Api.IntegrationTests;

/// <summary>Emissor e audiência do JWT usados pelas factories e pelos tokens forjados nos testes.</summary>
public static class TestJwt
{
    public const string Issuer = "agenda-api";
    public const string Audience = "agenda-web";
}
