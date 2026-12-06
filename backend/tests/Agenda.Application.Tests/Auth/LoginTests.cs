using Agenda.Application.Auth.Login;
using Agenda.Application.Common.Exceptions;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Auth;

public class LoginTests
{
    private const string GenericMessage = "E-mail ou senha inválidos.";
    private readonly AuthFixture _f = new();

    private LoginHandler Handler() => new(_f.Users, _f.Hasher, _f.Tokens);

    [Fact]
    public async Task Credenciais_validas_retornam_token()
    {
        var user = _f.SeedUser();

        var response = await Handler().Handle(new LoginCommand(" ANA@mail.com", "Senha123"), CancellationToken.None);

        response.AccessToken.ShouldBe("jwt");
        response.User.Id.ShouldBe(user.Id);
    }

    [Fact]
    public async Task Email_inexistente_lanca_AuthenticationFailed()
    {
        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => Handler().Handle(new LoginCommand("ninguem@mail.com", "Senha123"), CancellationToken.None));

        ex.Message.ShouldBe(GenericMessage);
        _f.Hasher.DidNotReceiveWithAnyArgs().Verify(default!, default!);
    }

    [Theory]
    [InlineData("ninguem@mail.com")]
    [InlineData("nao-e-email")]
    public async Task Usuario_inexistente_executa_hash_para_igualar_tempo(string email)
    {
        await Should.ThrowAsync<AuthenticationFailedException>(
            () => Handler().Handle(new LoginCommand(email, "Senha123"), CancellationToken.None));

        _f.Hasher.Received(1).Hash("Senha123");
    }

    [Fact]
    public async Task Senha_errada_lanca_AuthenticationFailed()
    {
        _f.SeedUser();

        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => Handler().Handle(new LoginCommand("ana@mail.com", "Errada123"), CancellationToken.None));

        ex.Message.ShouldBe(GenericMessage);
        _f.Tokens.DidNotReceiveWithAnyArgs().Generate(default!);
    }

    [Fact]
    public async Task Email_malformado_lanca_AuthenticationFailed()
    {
        var ex = await Should.ThrowAsync<AuthenticationFailedException>(
            () => Handler().Handle(new LoginCommand("nao-e-email", "Senha123"), CancellationToken.None));

        ex.Message.ShouldBe(GenericMessage);
    }
}

public class LoginValidatorTests
{
    [Theory]
    [InlineData(null, "Senha123", "Email")]
    [InlineData("ana@mail.com", "", "Password")]
    public void Campos_obrigatorios(string? email, string? password, string property)
        => new LoginValidator().Validate(new LoginCommand(email, password)).Errors
            .ShouldContain(e => e.PropertyName == property);

    [Fact]
    public void Nao_valida_formato_do_email()
        => new LoginValidator().Validate(new LoginCommand("nao-e-email", "x")).IsValid.ShouldBeTrue();
}
