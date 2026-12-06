# Lote 2 — Application (CQRS) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Criar `Agenda.Application` com os casos de uso (commands/queries MediatR), validação (FluentValidation via pipeline), mapeamento (Mapperly) e as interfaces (ports) que a Infrastructure implementará no lote 3 — tudo testado com dublês.

**Architecture:** Cada caso de uso é um par `Command/Query + Handler` (CQRS). Commands carregam agregados via `IContactRepository`/`IUserRepository` (EF no lote 3), salvam com `IUnitOfWork` e publicam os eventos de domínio com `IEventPublisher` **depois** do commit. Queries leem via `IContactQueries` (Dapper no lote 3) e já devolvem DTOs. Um `ValidationBehavior` roda os validators antes de qualquer handler. Os validators reaproveitam as fábricas dos value objects (fonte única das regras C2–C4).

**Tech Stack:** .NET 10, MediatR **12.5.0**, Riok.Mapperly 4.3.1, FluentValidation 12.2.0 (+ `FluentValidation.DependencyInjectionExtensions`), Microsoft.Extensions.Logging.Abstractions; testes com xUnit, Shouldly, NSubstitute.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 e 6.3)

## Global Constraints

- MediatR fixado em `12.5.0` (última versão livre; ≥13 exige licença comercial). Nunca atualizar.
- **Sem AutoMapper** (14.0.0 vulnerável, versões corrigidas são comerciais): mapeamento com **Mapperly** (`[Mapper]` estático, extensão `ToDto()`); nenhum handler recebe `IMapper`.
- `Agenda.Application` referencia apenas `Agenda.Domain` + os pacotes acima.
- Chaves de erro de validação em camelCase: `name`, `email`, `phone`, `password`, `page`, `pageSize`, `sortBy`.
- Mensagens em pt-BR.
- Isolamento (C1): contato inexistente **ou** de outro usuário → `NotFoundException("Contato", id)`; nunca 403.
- Paginação (C9): `page ≥ 1`, `pageSize` 1–50 (padrão 10), `sortBy` ∈ {`name`, `email`, `createdAt`} (padrão `name`); favoritos sempre primeiro (C6).
- Senha (U2): mín. 8 caracteres, ≥1 maiúscula, ≥1 minúscula, ≥1 dígito.
- Login inválido (U4): mesma exceção e mensagem `"E-mail ou senha inválidos."` para e-mail inexistente e senha errada.
- Herda as Global Constraints do lote 1 (`Directory.Build.props`, Shouldly, commits com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).

## Review Focus

1. Update/Toggle/Delete em contato de **outro usuário** → `NotFoundException` e `SaveChangesAsync` nunca chamado.
2. Update mantendo o **próprio** e-mail/telefone → não é conflito (checagem de unicidade exclui o próprio contato).
3. Checagem de duplicidade usa o valor **normalizado** (`" ANA@Mail.com"` colide com `ana@mail.com`; `"(11) 91234-5678"` colide com `11912345678`).
4. Se `SaveChangesAsync` lançar, **nenhum** evento é publicado.
5. Login com e-mail inexistente e com senha errada são indistinguíveis (mesma exceção e mensagem) — e o hasher não é chamado com hash nulo.

---

## Estrutura de arquivos

```
backend/src/Agenda.Application/
├── Agenda.Application.csproj
├── DependencyInjection.cs                      # AddApplication()
├── Abstractions/
│   ├── IContactRepository.cs  IUserRepository.cs  IUnitOfWork.cs
│   ├── IContactQueries.cs
│   ├── IPasswordHasher.cs  ITokenService.cs  ICurrentUser.cs
│   ├── IEventPublisher.cs  IDateTimeProvider.cs
├── Common/
│   ├── Behaviors/ValidationBehavior.cs  LoggingBehavior.cs
│   ├── Exceptions/ValidationException.cs  AuthenticationFailedException.cs
│   ├── Models/PagedResult.cs
│   └── Validation/ValueObjectRules.cs           # MustSatisfy(...)
├── Contacts/
│   ├── ContactDto.cs  ContactHistoryEntryDto.cs  ContactMapper.cs
│   ├── Create/  CreateContactCommand.cs  CreateContactValidator.cs  CreateContactHandler.cs
│   ├── Update/  UpdateContactCommand.cs  UpdateContactValidator.cs  UpdateContactHandler.cs
│   ├── ToggleFavorite/  ToggleFavoriteCommand.cs  ToggleFavoriteHandler.cs
│   ├── Delete/  DeleteContactCommand.cs  DeleteContactHandler.cs
│   └── Queries/ GetContactsQuery.cs  GetContactsValidator.cs  GetContactsHandler.cs
│                GetContactByIdQuery.cs  GetContactByIdHandler.cs
│                GetContactHistoryQuery.cs  GetContactHistoryHandler.cs
└── Auth/
    ├── AuthResponse.cs  UserDto.cs
    ├── Register/ RegisterUserCommand.cs  RegisterUserValidator.cs  RegisterUserHandler.cs
    └── Login/    LoginCommand.cs  LoginValidator.cs  LoginHandler.cs

backend/tests/Agenda.Application.Tests/
├── Common/ValidationBehaviorTests.cs  ValueObjectRulesTests.cs
├── Contacts/ContactHandlerFixture.cs          # dublês compartilhados
├── Contacts/CreateContactTests.cs  UpdateContactTests.cs  ToggleFavoriteTests.cs  DeleteContactTests.cs
├── Contacts/ContactQueriesTests.cs  ContactMapperTests.cs
├── Auth/RegisterUserTests.cs  LoginTests.cs
└── DependencyInjectionTests.cs
```

(Um arquivo por tipo para command/handler/validator mantém cada caso de uso fácil de achar e explicar.)

---

### Task 1: Projeto, ports, exceções, `PagedResult`, `ValueObjectRules` e `ValidationBehavior`

**Files:** Create: `Agenda.Application.csproj`, `Abstractions/*`, `Common/**`. Test: `Common/ValidationBehaviorTests.cs`, `Common/ValueObjectRulesTests.cs`.

**Interfaces:**
- Consumes: `Contact`, `User`, `IDomainEvent`, value objects, `DomainValidationException` (lote 1).
- Produces:
  - `interface IContactRepository { Task<Contact?> GetByIdAsync(Guid id, CancellationToken ct); Task<bool> EmailInUseAsync(Guid userId, EmailAddress email, Guid? exceptContactId, CancellationToken ct); Task<bool> PhoneInUseAsync(Guid userId, PhoneNumber phone, Guid? exceptContactId, CancellationToken ct); void Add(Contact c); void Remove(Contact c); void SetExpectedVersion(Contact c, uint version); }`
  - `interface IUserRepository { Task<User?> GetByEmailAsync(EmailAddress email, CancellationToken ct); Task<bool> EmailExistsAsync(EmailAddress email, CancellationToken ct); void Add(User u); }`
  - `interface IUnitOfWork { Task SaveChangesAsync(CancellationToken ct); }` — doc: a implementação traduz falha de concorrência e violação de índice único em `ConflictException`.
  - `interface IPasswordHasher { string Hash(string password); bool Verify(string hash, string password); }`
  - `interface ITokenService { (string AccessToken, DateTime ExpiresAt) Generate(User user); }`
  - `interface ICurrentUser { Guid UserId { get; } }` — doc: lança `AuthenticationFailedException` se não houver usuário autenticado.
  - `interface IEventPublisher { Task PublishAsync(IReadOnlyCollection<IDomainEvent> events, CancellationToken ct); }` — doc: implementações **não** lançam (logam a falha).
  - `interface IDateTimeProvider { DateTime UtcNow { get; } }`
  - `sealed class RequestValidationException(IReadOnlyDictionary<string, string[]> errors) : Exception("Um ou mais campos são inválidos.")` com `Errors`.
  - `sealed class AuthenticationFailedException(string message = "E-mail ou senha inválidos.") : Exception`
  - `sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount) { int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize); }`
  - `static class ValueObjectRules { IRuleBuilderOptionsConditions<T, string?> MustSatisfy<T>(this IRuleBuilder<T, string?> rule, Action<string?> factory); }` — `Custom`: chama `factory(value)`, captura `DomainValidationException` e adiciona a falha com `ex.Message`.
  - `sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull` — roda todos os validators; se houver falhas, lança `RequestValidationException` agrupando por `JsonNamingPolicy.CamelCase.ConvertName(PropertyName)` com mensagens distintas.

- [ ] **Step 1: Scaffold**

```bash
cd backend
dotnet new classlib -n Agenda.Application -o src/Agenda.Application && rm src/Agenda.Application/Class1.cs
dotnet new xunit -n Agenda.Application.Tests -o tests/Agenda.Application.Tests && rm tests/Agenda.Application.Tests/UnitTest1.cs
dotnet sln Agenda.slnx add src/Agenda.Application tests/Agenda.Application.Tests
dotnet add src/Agenda.Application reference src/Agenda.Domain
dotnet add src/Agenda.Application package MediatR --version 12.5.0
dotnet add src/Agenda.Application package Riok.Mapperly
dotnet add src/Agenda.Application package FluentValidation
dotnet add src/Agenda.Application package FluentValidation.DependencyInjectionExtensions
dotnet add src/Agenda.Application package Microsoft.Extensions.Logging.Abstractions
dotnet add tests/Agenda.Application.Tests reference src/Agenda.Application
dotnet add tests/Agenda.Application.Tests package Shouldly
dotnet add tests/Agenda.Application.Tests package NSubstitute
```
Limpar `TargetFramework/Nullable/ImplicitUsings` dos csproj gerados (já estão no `Directory.Build.props`).

- [ ] **Step 2: Testes que falham**

`ValidationBehaviorTests` (request de teste `record Ping(string? Name) : IRequest<string>` com validator inline exigindo `Name` não vazio e `Name.Length ≥ 3`):
- `Sem_erros_chama_o_next` → retorno do `next` é devolvido.
- `Com_erros_lanca_ValidationException_sem_chamar_next` → `Errors["name"]` contém a mensagem; flag do `next` continua `false`.
- `Sem_validators_chama_o_next`.

`ValueObjectRulesTests` (validator inline `RuleFor(x => x.Phone).MustSatisfy(v => PhoneNumber.Create(v))`):
- `"(11) 91234-5678"` → válido.
- `"123"` → inválido, mensagem igual à do `PhoneNumber` (`"O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular)."`).
- `null` → inválido, `"O telefone é obrigatório."`.

- [ ] **Step 3: Rodar e ver falhar** — `dotnet test backend/Agenda.slnx` → erro de compilação.
- [ ] **Step 4: Implementar** conforme Interfaces.
- [ ] **Step 5: Rodar** → PASS, 0 warnings.
- [ ] **Step 6: Commit** — `feat(application): cria projeto Application com ports, ValidationBehavior e regras de value object`

---

### Task 2: `ContactDto`, mapper (Mapperly) e `CreateContact`

**Files:** Create: `Contacts/ContactDto.cs`, `Contacts/ContactMapper.cs`, `Contacts/Create/*`. Test: `Contacts/ContactHandlerFixture.cs`, `ContactMapperTests.cs`, `CreateContactTests.cs`.

**Interfaces:**
- Produces:
  - `sealed record ContactDto(Guid Id, string Name, string Email, string Phone, string PhoneFormatted, bool IsFavorite, DateTime CreatedAt, DateTime? UpdatedAt, uint Version)` — `Phone` = só dígitos; `PhoneFormatted` = `PhoneNumber.Format`.
  - `[Mapper] public static partial class ContactMapper { public static partial ContactDto ToDto(this Contact contact); }` — `Name/Email/Phone` ← `.Value` (métodos privados `string Map(PersonName)` etc.); `PhoneFormatted` ← `Phone.Formatted` via `[MapProperty]`. Propriedades não mapeadas viram warning → erro de build (TreatWarningsAsErrors).
  - `sealed record CreateContactCommand(string? Name, string? Email, string? Phone, bool IsFavorite) : IRequest<ContactDto>`
  - `CreateContactValidator : AbstractValidator<CreateContactCommand>` — `Name/Email/Phone` com `MustSatisfy` das fábricas.
  - `CreateContactHandler(IContactRepository, IUnitOfWork, IEventPublisher, ICurrentUser, IDateTimeProvider)`.
  - Mensagens de conflito: `"Você já possui um contato com este e-mail."` / `"Você já possui um contato com este telefone."`
- Fixture de teste `ContactHandlerFixture`: propriedades `Repo`, `Uow`, `Publisher`, `CurrentUser` (UserId fixo), `Clock` (UtcNow = 2026-12-06 12:00 UTC); método `Contact SeedContact(Guid? userId = null, string email = "ana@mail.com", string phone = "11912345678")` que cria o contato, limpa os eventos e configura `Repo.GetByIdAsync(id)`.

- [ ] **Step 1: Testes que falham**
  - `ContactMapperTests.ToDto_mapeia_todos_os_campos` → `Id`, `Name`, `Email`, `IsFavorite`, `CreatedAt`, `Version` iguais aos do contato.
  - `ContactMapperTests.ToDto_mapeia_telefone_formatado` → `Phone == "11912345678"`, `PhoneFormatted == "(11) 91234-5678"`.
  - `CreateContactTests.Cria_salva_publica_e_retorna_dto` → `Repo.Received().Add(Arg.Is<Contact>(c => c.UserId == fixture.UserId))`; `Uow.Received(1).SaveChangesAsync`; `Publisher.Received(1).PublishAsync(Arg.Is<IReadOnlyCollection<IDomainEvent>>(e => e.Single() is ContactCreated), …)`; DTO com `CreatedAt == clock`.
  - `CreateContactTests.Email_duplicado_normalizado_lanca_Conflict` → `Repo.EmailInUseAsync(userId, EmailAddress.Create("ana@mail.com"), null, …)` retorna `true`; comando com `" ANA@Mail.com "` → `ConflictException`; `Uow.DidNotReceive().SaveChangesAsync`.
  - `CreateContactTests.Telefone_duplicado_lanca_Conflict` → idem com `"(11) 91234-5678"` vs `PhoneNumber.Create("11912345678")`.
  - `CreateContactTests.Falha_ao_salvar_nao_publica` → `Uow.SaveChangesAsync` lança `ConflictException`; `Publisher.DidNotReceiveWithAnyArgs().PublishAsync`.
  - `CreateContactValidatorTests` (no mesmo arquivo) → comando com `Name="Al"`, `Email="x"`, `Phone="1"` produz erros em `Name`, `Email`, `Phone`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** Ordem no handler: criar VOs → `EmailInUseAsync`/`PhoneInUseAsync` (exceptContactId `null`) → `Contact.Create(currentUser.UserId, …, clock.UtcNow)` → `Add` → `SaveChangesAsync` → `PublishAsync(contact.DomainEvents.ToList())` → `ClearDomainEvents()` → `contact.ToDto()`.
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(application): adiciona CreateContact com validação, mapeamento e publicação de eventos`

---

### Task 3: `UpdateContact`, `ToggleFavorite`, `DeleteContact`

**Files:** Create: `Contacts/Update/*`, `Contacts/ToggleFavorite/*`, `Contacts/Delete/*`. Test: `UpdateContactTests.cs`, `ToggleFavoriteTests.cs`, `DeleteContactTests.cs`.

**Interfaces:**
- Consumes: fixture e mapeamento da Task 2.
- Produces:
  - `sealed record UpdateContactCommand(Guid Id, string? Name, string? Email, string? Phone, uint Version) : IRequest<ContactDto>` + `UpdateContactValidator` (mesmas regras do Create).
  - `sealed record ToggleFavoriteCommand(Guid Id) : IRequest<ContactDto>`
  - `sealed record DeleteContactCommand(Guid Id) : IRequest`
  - Carregamento comum: `Repo.GetByIdAsync(id)`; `null` ou `!BelongsTo(currentUser.UserId)` → `NotFoundException("Contato", id)`. Extrair como método de extensão `Task<Contact> GetOwnedAsync(this IContactRepository repo, Guid id, Guid userId, CancellationToken ct)` em `Contacts/ContactRepositoryExtensions.cs`.

- [ ] **Step 1: Testes que falham**
  - Update: `Atualiza_define_versao_esperada_salva_e_publica` (`Repo.Received().SetExpectedVersion(contact, 7u)`; evento `ContactUpdated`); `Mantendo_proprio_email_nao_e_conflito` (verifica que `EmailInUseAsync` foi chamado com `exceptContactId == contact.Id`); `Email_de_outro_contato_lanca_Conflict`; `Contato_de_outro_usuario_lanca_NotFound_e_nao_salva`; `Contato_inexistente_lanca_NotFound`; `Sem_mudancas_salva_mas_nao_publica_evento` (`PublishAsync` recebe coleção vazia **ou** não é chamado — implementar: só publicar se `DomainEvents.Count > 0`; testar `DidNotReceiveWithAnyArgs`).
  - Toggle: `Inverte_favorito_e_publica_ContactFavoriteToggled`; `Contato_de_outro_usuario_lanca_NotFound`.
  - Delete: `Remove_salva_e_publica_ContactDeleted` (`Repo.Received().Remove(contact)`); `Contato_de_outro_usuario_lanca_NotFound_e_nao_remove`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.** Regra de publicação (vale também para o Create — refatorar para um helper privado/extensão `PublishAndClearAsync(this IEventPublisher, AggregateRoot, CancellationToken)` em `Contacts/EventPublisherExtensions.cs`, que não chama o publisher quando não há eventos).
- [ ] **Step 4: Rodar** → PASS (incluindo os testes da Task 2).
- [ ] **Step 5: Commit** — `feat(application): adiciona UpdateContact, ToggleFavorite e DeleteContact`

---

### Task 4: Queries (`GetContacts`, `GetContactById`, `GetContactHistory`)

**Files:** Create: `Contacts/Queries/*`, `Contacts/ContactHistoryEntryDto.cs`. Test: `ContactQueriesTests.cs`.

**Interfaces:**
- Produces:
  - `interface IContactQueries { Task<PagedResult<ContactDto>> ListAsync(Guid userId, GetContactsQuery query, CancellationToken ct); Task<ContactDto?> GetByIdAsync(Guid userId, Guid contactId, CancellationToken ct); Task<IReadOnlyList<ContactHistoryEntryDto>> GetHistoryAsync(Guid userId, Guid contactId, CancellationToken ct); }` em `Abstractions/IContactQueries.cs` (implementado com Dapper no lote 3).
  - `sealed record GetContactsQuery(int Page = 1, int PageSize = 10, string? Search = null, string SortBy = "name", bool Descending = false) : IRequest<PagedResult<ContactDto>>` + `static readonly IReadOnlySet<string> AllowedSortFields = {"name","email","createdAt"}` (case-insensitive).
  - `GetContactsValidator` — `Page ≥ 1`; `PageSize` 1–50; `SortBy` ∈ `AllowedSortFields`; `Search` máx. 100.
  - `sealed record GetContactByIdQuery(Guid Id) : IRequest<ContactDto>` — `null` do `IContactQueries` → `NotFoundException("Contato", id)`.
  - `sealed record GetContactHistoryQuery(Guid Id) : IRequest<IReadOnlyList<ContactHistoryEntryDto>>` — devolve a lista (vazia se não houver; o filtro por `userId` garante o isolamento).
  - `sealed record ContactHistoryEntryDto(Guid Id, string Action, string Payload, DateTime OccurredAt)` — `Action` ∈ {`Created`,`Updated`,`FavoriteToggled`,`Deleted`}.

- [ ] **Step 1: Testes que falham**
  - `GetContacts_repassa_userId_e_query` → `Queries.Received().ListAsync(userId, query, …)` e devolve o resultado.
  - `GetContactsValidator` theory: `(0,10,"name")`, `(1,0,"name")`, `(1,51,"name")`, `(1,10,"phone")` inválidos (chaves `page`, `pageSize`, `pageSize`, `sortBy` após o behavior — aqui testar `PropertyName`); `(1,50,"createdAt")` e `(1,10,"Email")` válidos.
  - `GetContactById_inexistente_lanca_NotFound`; `GetContactById_repassa_userId`.
  - `GetContactHistory_repassa_userId_e_id`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(application): adiciona queries de listagem, detalhe e histórico de contatos`

---

### Task 5: Auth — `RegisterUser` e `Login`

**Files:** Create: `Auth/**`. Test: `Auth/RegisterUserTests.cs`, `Auth/LoginTests.cs`.

**Interfaces:**
- Produces:
  - `sealed record UserDto(Guid Id, string Name, string Email)`
  - `sealed record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User)`
  - `sealed record RegisterUserCommand(string? Name, string? Email, string? Password) : IRequest<AuthResponse>` + `RegisterUserValidator` (`Name`/`Email` via `MustSatisfy`; `Password`: obrigatória, mín. 8, regex `[A-Z]`, `[a-z]`, `\d`, cada uma com mensagem própria).
  - `RegisterUserHandler(IUserRepository, IUnitOfWork, IPasswordHasher, ITokenService, IDateTimeProvider)` — e-mail existente → `ConflictException("Já existe uma conta com este e-mail.")`.
  - `sealed record LoginCommand(string? Email, string? Password) : IRequest<AuthResponse>` + `LoginValidator` (ambos obrigatórios; **sem** checar formato do e-mail além de não-vazio).
  - `LoginHandler(IUserRepository, IPasswordHasher, ITokenService)` — e-mail que não passa em `EmailAddress.Create`, usuário inexistente ou `Verify == false` → `AuthenticationFailedException()`.
  - Mapeamento `User → UserDto` em `[Mapper] static partial class UserMapper { static partial UserDto ToDto(this User user); }` (`Auth/UserMapper.cs`).

- [ ] **Step 1: Testes que falham**
  - Register: `Cria_usuario_com_hash_e_retorna_token` (`Hasher.Hash("Senha123")` → `"HASH"`; `Users.Received().Add(Arg.Is<User>(u => u.PasswordHash == "HASH"))`; `AuthResponse.AccessToken == "jwt"`); `Email_existente_lanca_Conflict_e_nao_salva`; validator theory: `"curta1A"`, `"semmaiuscula1"`, `"SEMMINUSCULA1"`, `"SemDigitos"` → erro em `Password`; `"Senha123"` válido.
  - Login: `Credenciais_validas_retornam_token`; `Email_inexistente_lanca_AuthenticationFailed` (e `Hasher.DidNotReceiveWithAnyArgs().Verify`); `Senha_errada_lanca_AuthenticationFailed`; `Email_malformado_lanca_AuthenticationFailed` (não `DomainValidationException`); as três mensagens iguais a `"E-mail ou senha inválidos."`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(application): adiciona registro e login de usuário`

---

### Task 6: `AddApplication()` + `LoggingBehavior`

**Files:** Create: `DependencyInjection.cs`, `Common/Behaviors/LoggingBehavior.cs`. Test: `DependencyInjectionTests.cs`.

**Interfaces:**
- Produces:
  - `static IServiceCollection AddApplication(this IServiceCollection services)` — registra MediatR (handlers do assembly), behaviors na ordem `LoggingBehavior` → `ValidationBehavior` e validators do assembly.
  - `sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<…>` — loga nome do request e duração (ms) em `Information`; em exceção loga `Warning` e relança. **Não** loga o conteúdo do request (contém senha).

- [ ] **Step 1: Testes que falham** (`ServiceCollection` + `AddLogging()` + `AddApplication()` + substitutos NSubstitute para todos os ports)
  - `Resolve_IMediator_e_todos_os_handlers` → `Send(new GetContactByIdQuery(id))` com `IContactQueries` substituto retornando DTO → recebe o DTO.
  - `Pipeline_valida_antes_do_handler` → `Send(new CreateContactCommand("Al", "x", "1", false))` → `RequestValidationException` com chaves `name`, `email`, `phone`; `IContactRepository` sem chamadas.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar a suíte inteira** — `dotnet test backend/Agenda.slnx` → todos PASS, 0 warnings.
- [ ] **Step 5: Commit** — `feat(application): registra MediatR, validators e behaviors via AddApplication`
