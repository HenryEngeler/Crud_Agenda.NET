using Agenda.Application.Auth.Register;
using Agenda.Domain.Exceptions;
using Agenda.Domain.Users;
using Agenda.Domain.ValueObjects;
using NSubstitute;
using Shouldly;

namespace Agenda.Application.Tests.Auth;

public class RegisterUserTests
{
    private readonly AuthFixture _f = new();

    private RegisterUserHandler Handler() => new(_f.Users, _f.Uow, _f.Hasher, _f.Tokens, _f.Clock);

    [Fact]
    public async Task Cria_usuario_com_hash_e_retorna_token()
    {
        var response = await Handler().Handle(
            new RegisterUserCommand("Ana Maria", " Ana@Mail.com ", "Senha123"), CancellationToken.None);

        _f.Users.Received(1).Add(Arg.Is<User>(u => u.PasswordHash == "HASH" && u.Email.Value == "ana@mail.com"));
        await _f.Uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        response.AccessToken.ShouldBe("jwt");
        response.ExpiresAt.ShouldBe(AuthFixture.Now.AddHours(1));
        response.User.Email.ShouldBe("ana@mail.com");
        response.User.Name.ShouldBe("Ana Maria");
    }

    [Fact]
    public async Task Email_existente_lanca_Conflict_e_nao_salva()
    {
        _f.Users.EmailExistsAsync(EmailAddress.Create("ana@mail.com"), Arg.Any<CancellationToken>()).Returns(true);

        var ex = await Should.ThrowAsync<ConflictException>(() => Handler().Handle(
            new RegisterUserCommand("Ana Maria", "ANA@mail.com", "Senha123"), CancellationToken.None));

        ex.Message.ShouldBe("Já existe uma conta com este e-mail.");
        await _f.Uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}

public class RegisterUserValidatorTests
{
    private readonly RegisterUserValidator _validator = new();

    [Theory]
    [InlineData("curta1A")]
    [InlineData("semmaiuscula1")]
    [InlineData("SEMMINUSCULA1")]
    [InlineData("SemDigitos")]
    [InlineData(null)]
    public void Senha_fraca_e_invalida(string? password)
        => _validator.Validate(new RegisterUserCommand("Ana Maria", "ana@mail.com", password)).Errors
            .ShouldContain(e => e.PropertyName == "Password");

    [Fact]
    public void Dados_validos_passam()
        => _validator.Validate(new RegisterUserCommand("Ana Maria", "ana@mail.com", "Senha123")).IsValid.ShouldBeTrue();

    [Fact]
    public void Nome_e_email_usam_regras_do_dominio()
        => _validator.Validate(new RegisterUserCommand("Al", "x", "Senha123")).Errors
            .Select(e => e.PropertyName).Distinct().ShouldBe(["Name", "Email"], ignoreOrder: true);
}
