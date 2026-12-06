# Lote 1 — Solução .NET + Domínio — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Criar a solução .NET 10 com o projeto `Agenda.Domain` (value objects, entidades, eventos e exceções) totalmente coberto por testes de unidade.

**Architecture:** O domínio não depende de nada. As invariantes das regras C2–C4 vivem em value objects imutáveis (`PersonName`, `EmailAddress`, `PhoneNumber`). `Contact` é um aggregate root que registra eventos de domínio a cada mudança; a Application (lote 2) os publica.

**Tech Stack:** .NET 10, C# (latest), xUnit, Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 e 6.2)

## Global Constraints

- `TargetFramework` = `net10.0`; `Nullable` = enable; `ImplicitUsings` = enable; `TreatWarningsAsErrors` = true (via `backend/Directory.Build.props`).
- `Agenda.Domain` não referencia nenhum pacote NuGet.
- Asserções com **Shouldly** (FluentAssertions v8 é comercial — proibido).
- Nomes de campo nos erros de validação: `"name"`, `"email"`, `"phone"` (o front e a API usam esses nomes).
- Mensagens de erro em pt-BR.
- Commits terminam com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. Entrada `null`, vazia ou só espaços em qualquer value object → `DomainValidationException` com o campo certo, nunca `NullReferenceException`/`ArgumentNullException`.
2. Telefone colado com DDI (`+55 (11) 91234-5678`) → aceito, removendo o `55` inicial quando sobrarem 12–13 dígitos.
3. Nomes reais com acento, apóstrofo e hífen (`José D'Ávila`, `Ana-Maria`) → aceitos; dígitos e símbolos (`João2`, `Ana@`) → rejeitados.
4. E-mail com maiúsculas e espaços nas pontas (`  Ana@Mail.COM `) → normalizado para `ana@mail.com` (é ele que garante a unicidade C5).
5. `Update` com os mesmos valores do contato → não deve gerar `ContactUpdated` (evita auditoria falsa).

---

## Estrutura de arquivos

```
backend/
├── Agenda.sln
├── Directory.Build.props
├── src/Agenda.Domain/
│   ├── Agenda.Domain.csproj
│   ├── Common/AggregateRoot.cs        # Id + lista de eventos
│   ├── Common/IDomainEvent.cs
│   ├── Exceptions/DomainException.cs            # base abstrata
│   ├── Exceptions/DomainValidationException.cs  # Field + Message
│   ├── Exceptions/NotFoundException.cs
│   ├── Exceptions/ConflictException.cs
│   ├── ValueObjects/PersonName.cs
│   ├── ValueObjects/EmailAddress.cs
│   ├── ValueObjects/PhoneNumber.cs
│   ├── Contacts/Contact.cs
│   ├── Contacts/ContactEvents.cs      # 4 records de evento
│   └── Users/User.cs
└── tests/Agenda.Domain.Tests/
    ├── ValueObjects/PersonNameTests.cs
    ├── ValueObjects/EmailAddressTests.cs
    ├── ValueObjects/PhoneNumberTests.cs
    ├── Contacts/ContactTests.cs
    └── Users/UserTests.cs
```

---

### Task 1: Scaffold da solução + exceções + `PersonName`

**Files:**
- Create: `backend/Agenda.sln`, `backend/Directory.Build.props`, `backend/src/Agenda.Domain/*` (csproj, `Exceptions/*`, `ValueObjects/PersonName.cs`)
- Test: `backend/tests/Agenda.Domain.Tests/ValueObjects/PersonNameTests.cs`

**Interfaces:**
- Produces:
  - `abstract class DomainException(string message) : Exception`
  - `sealed class DomainValidationException(string field, string message) : DomainException` com `string Field { get; }`
  - `sealed class NotFoundException(string resource, object key) : DomainException` — mensagem `"{resource} '{key}' não encontrado."`
  - `sealed class ConflictException(string message) : DomainException`
  - `sealed record PersonName { string Value { get; } static PersonName Create(string? raw); override string ToString() => Value; }` — construtor privado.

- [ ] **Step 1: Scaffold**

```bash
cd backend
dotnet new sln -n Agenda
dotnet new classlib -n Agenda.Domain -o src/Agenda.Domain
dotnet new xunit -n Agenda.Domain.Tests -o tests/Agenda.Domain.Tests
dotnet sln add src/Agenda.Domain tests/Agenda.Domain.Tests
dotnet add tests/Agenda.Domain.Tests reference src/Agenda.Domain
dotnet add tests/Agenda.Domain.Tests package Shouldly
```
Remover `Class1.cs`/`UnitTest1.cs`. Criar `Directory.Build.props` com os valores das Global Constraints (remover duplicatas dos csproj).

- [ ] **Step 2: Escrever os testes que falham** (`PersonNameTests`)

```csharp
[Theory]
[InlineData("  Ana   Maria  ", "Ana Maria")]
[InlineData("José D'Ávila", "José D'Ávila")]
[InlineData("Ana-Maria", "Ana-Maria")]
public void Create_normaliza_e_aceita_nomes_validos(string raw, string expected)
    => PersonName.Create(raw).Value.ShouldBe(expected);

[Theory]
[InlineData(null)] [InlineData("")] [InlineData("   ")]
[InlineData("Al")]            // < 3
[InlineData("João2")] [InlineData("Ana@")] [InlineData("-Ana")]
public void Create_rejeita_nomes_invalidos(string? raw)
    => Should.Throw<DomainValidationException>(() => PersonName.Create(raw))
             .Field.ShouldBe("name");

[Fact]
public void Create_rejeita_mais_de_100_caracteres()
    => Should.Throw<DomainValidationException>(() => PersonName.Create(new string('a', 101)));

[Fact]
public void Create_aceita_exatamente_100_caracteres()
    => PersonName.Create(new string('a', 100)).Value.Length.ShouldBe(100);

[Fact]
public void Igualdade_por_valor()
    => PersonName.Create("Ana Maria").ShouldBe(PersonName.Create(" Ana  Maria "));
```

- [ ] **Step 3: Rodar e ver falhar** — `dotnet test` → erro de compilação (`PersonName` inexistente).

- [ ] **Step 4: Implementar** exceções e `PersonName`. Normalização: `Trim()` + colapsar espaços (`Regex @"\s+"` → `" "`). Validação após normalizar: tamanho 3–100 e regex `^\p{L}[\p{L} '\-]*$`.

- [ ] **Step 5: Rodar** — `dotnet test` → todos PASS, 0 warnings.

- [ ] **Step 6: Commit** — `feat(domain): cria solução, exceções de domínio e PersonName`

---

### Task 2: `EmailAddress`

**Files:**
- Create: `backend/src/Agenda.Domain/ValueObjects/EmailAddress.cs`
- Test: `backend/tests/Agenda.Domain.Tests/ValueObjects/EmailAddressTests.cs`

**Interfaces:**
- Produces: `sealed record EmailAddress { string Value { get; } static EmailAddress Create(string? raw); override string ToString() => Value; }`

- [ ] **Step 1: Testes que falham**

```csharp
[Theory]
[InlineData("  Ana@Mail.COM ", "ana@mail.com")]
[InlineData("joao.silva+tag@empresa.com.br", "joao.silva+tag@empresa.com.br")]
public void Create_normaliza(string raw, string expected) => EmailAddress.Create(raw).Value.ShouldBe(expected);

[Theory]
[InlineData(null)] [InlineData("")] [InlineData("  ")]
[InlineData("ana")] [InlineData("ana@")] [InlineData("ana@mail")] [InlineData("ana @mail.com")] [InlineData("a@b@c.com")]
public void Create_rejeita_invalidos(string? raw)
    => Should.Throw<DomainValidationException>(() => EmailAddress.Create(raw)).Field.ShouldBe("email");

[Fact]
public void Create_rejeita_mais_de_150_caracteres()
    => Should.Throw<DomainValidationException>(() => EmailAddress.Create(new string('a', 142) + "@mail.com")); // 151 caracteres
```

- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** `Trim().ToLowerInvariant()`; máx. 150; regex `^[^@\s]+@[^@\s]+\.[^@\s]+$`.
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(domain): adiciona EmailAddress`

---

### Task 3: `PhoneNumber`

**Files:**
- Create: `backend/src/Agenda.Domain/ValueObjects/PhoneNumber.cs`
- Test: `backend/tests/Agenda.Domain.Tests/ValueObjects/PhoneNumberTests.cs`

**Interfaces:**
- Produces: `sealed record PhoneNumber { string Value { get; } /* só dígitos */ string Formatted { get; } static PhoneNumber Create(string? raw); static string Format(string digits); }` — `Format` é público porque o lote 2 (AutoMapper/Dapper) formata strings vindas do banco.

- [ ] **Step 1: Testes que falham**

```csharp
[Theory]
[InlineData("(11) 91234-5678", "11912345678", "(11) 91234-5678")]
[InlineData("1133334444",      "1133334444",  "(11) 3333-4444")]
[InlineData("+55 (21) 98888-7777", "21988887777", "(21) 98888-7777")]
[InlineData("55 21 3333-4444",     "2133334444",  "(21) 3333-4444")]
public void Create_normaliza_e_formata(string raw, string digits, string formatted)
{
    var phone = PhoneNumber.Create(raw);
    phone.Value.ShouldBe(digits);
    phone.Formatted.ShouldBe(formatted);
}

[Theory]
[InlineData(null)] [InlineData("")] [InlineData("abc")]
[InlineData("123456789")]       // 9 dígitos
[InlineData("119123456789")]    // 12 dígitos sem 55
[InlineData("0912345678")]      // DDD < 11
[InlineData("2012345678")]      // DDD termina em 0
[InlineData("11812345678")]     // celular sem 9
public void Create_rejeita_invalidos(string? raw)
    => Should.Throw<DomainValidationException>(() => PhoneNumber.Create(raw)).Field.ShouldBe("phone");
```

- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** Extrair dígitos; se 12–13 dígitos e começar com `"55"`, remover o prefixo; exigir 10 ou 11; DDD = 2 primeiros dígitos, entre 11 e 99 e segundo dígito ≠ `'0'`; se 11 dígitos, o 3º deve ser `'9'`. `Format`: 11 → `(DD) NNNNN-NNNN`, 10 → `(DD) NNNN-NNNN`.
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(domain): adiciona PhoneNumber com padrão brasileiro`

---

### Task 4: `AggregateRoot`, eventos, `Contact` e `User`

**Files:**
- Create: `Common/AggregateRoot.cs`, `Common/IDomainEvent.cs`, `Contacts/Contact.cs`, `Contacts/ContactEvents.cs`, `Users/User.cs`
- Test: `Contacts/ContactTests.cs`, `Users/UserTests.cs`

**Interfaces:**
- Consumes: `PersonName`, `EmailAddress`, `PhoneNumber` (Tasks 1–3).
- Produces:
  - `interface IDomainEvent { DateTime OccurredAt { get; } }`
  - `abstract class AggregateRoot { Guid Id { get; protected set; } IReadOnlyCollection<IDomainEvent> DomainEvents { get; } protected void Raise(IDomainEvent e); void ClearDomainEvents(); }`
  - Records (em `ContactEvents.cs`), todos `: IDomainEvent`:
    - `ContactCreated(Guid ContactId, Guid UserId, string Name, string Email, string Phone, bool IsFavorite, DateTime OccurredAt)`
    - `ContactUpdated(Guid ContactId, Guid UserId, string Name, string Email, string Phone, DateTime OccurredAt)`
    - `ContactFavoriteToggled(Guid ContactId, Guid UserId, bool IsFavorite, DateTime OccurredAt)`
    - `ContactDeleted(Guid ContactId, Guid UserId, DateTime OccurredAt)`
  - `sealed class Contact : AggregateRoot` — props `Guid UserId, PersonName Name, EmailAddress Email, PhoneNumber Phone, bool IsFavorite, DateTime CreatedAt, DateTime? UpdatedAt, uint Version` (setters privados; `Version` é preenchido pelo EF/xmin no lote 3; construtor privado sem parâmetros para o EF).
    - `static Contact Create(Guid userId, PersonName name, EmailAddress email, PhoneNumber phone, bool isFavorite, DateTime now)` — gera `Guid.CreateVersion7()`, levanta `ContactCreated`. Lança `DomainValidationException("userId", ...)` se `userId == Guid.Empty`.
    - `void Update(PersonName name, EmailAddress email, PhoneNumber phone, DateTime now)` — se nada mudou, não faz nada; senão atualiza, seta `UpdatedAt` e levanta `ContactUpdated`.
    - `void ToggleFavorite(DateTime now)` — inverte, seta `UpdatedAt` e levanta `ContactFavoriteToggled`.
    - `void MarkAsDeleted(DateTime now)` — levanta `ContactDeleted` (a remoção física é do repositório).
    - `bool BelongsTo(Guid userId)`
  - `sealed class User : AggregateRoot` — props `PersonName Name, EmailAddress Email, string PasswordHash, DateTime CreatedAt`; `static User Create(PersonName name, EmailAddress email, string passwordHash, DateTime now)` — `passwordHash` vazio/branco → `DomainValidationException("password", ...)`.

- [ ] **Step 1: Testes que falham** (`ContactTests`; helper `NewContact()` com valores válidos e `Now = new DateTime(2026,12,6,12,0,0,DateTimeKind.Utc)`)

```csharp
[Fact] public void Create_preenche_campos_e_levanta_ContactCreated()
{
    var c = NewContact();
    c.Id.ShouldNotBe(Guid.Empty);
    c.CreatedAt.ShouldBe(Now);
    c.UpdatedAt.ShouldBeNull();
    var e = c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactCreated>();
    e.ContactId.ShouldBe(c.Id);
    e.Phone.ShouldBe("11912345678");
}

[Fact] public void Create_rejeita_userId_vazio()
    => Should.Throw<DomainValidationException>(() => Contact.Create(Guid.Empty, Name, Email, Phone, false, Now));

[Fact] public void Update_com_mudanca_atualiza_e_levanta_ContactUpdated()
{
    var c = NewContact(); c.ClearDomainEvents();
    c.Update(PersonName.Create("Outro Nome"), Email, Phone, Now.AddMinutes(1));
    c.Name.Value.ShouldBe("Outro Nome");
    c.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactUpdated>();
}

[Fact] public void Update_sem_mudanca_nao_levanta_evento()
{
    var c = NewContact(); c.ClearDomainEvents();
    c.Update(Name, Email, Phone, Now.AddMinutes(1));
    c.DomainEvents.ShouldBeEmpty();
    c.UpdatedAt.ShouldBeNull();
}

[Fact] public void ToggleFavorite_inverte_e_levanta_evento()
{
    var c = NewContact(); c.ClearDomainEvents();
    c.ToggleFavorite(Now);
    c.IsFavorite.ShouldBeTrue();
    c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactFavoriteToggled>().IsFavorite.ShouldBeTrue();
}

[Fact] public void MarkAsDeleted_levanta_ContactDeleted()
{
    var c = NewContact(); c.ClearDomainEvents();
    c.MarkAsDeleted(Now);
    c.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<ContactDeleted>().ContactId.ShouldBe(c.Id);
}

[Fact] public void BelongsTo_compara_dono()
{
    var c = NewContact();
    c.BelongsTo(UserId).ShouldBeTrue();
    c.BelongsTo(Guid.NewGuid()).ShouldBeFalse();
}
```

`UserTests`: `Create_preenche_campos` (email normalizado, `CreatedAt == now`) e `Create_rejeita_hash_vazio` (`Field == "password"`).

- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar** conforme as Interfaces.
- [ ] **Step 4: Rodar a suíte inteira** — `dotnet test backend/Agenda.sln` → todos PASS, 0 warnings.
- [ ] **Step 5: Commit** — `feat(domain): adiciona agregados Contact e User com eventos de domínio`
