using Agenda.Infrastructure.Security;
using Shouldly;

namespace Agenda.Infrastructure.Tests.Security;

public class PasswordHasherServiceTests
{
    [Fact]
    public void Hash_nao_e_a_senha_e_verifica()
    {
        var hasher = new PasswordHasherService();

        var hash = hasher.Hash("Senha123");

        hash.ShouldNotBe("Senha123");
        hasher.Verify(hash, "Senha123").ShouldBeTrue();
        hasher.Verify(hash, "Errada123").ShouldBeFalse();
    }

    [Fact]
    public void Hashes_da_mesma_senha_sao_diferentes()
    {
        var hasher = new PasswordHasherService();
        hasher.Hash("Senha123").ShouldNotBe(hasher.Hash("Senha123"));
    }
}
