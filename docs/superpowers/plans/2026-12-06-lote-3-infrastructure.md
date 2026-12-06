# Lote 3 — Infrastructure — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Criar `Agenda.Infrastructure` implementando os ports do lote 2: persistência com EF Core + PostgreSQL (migrations, xmin, índices únicos), leituras com Dapper, hash de senha, JWT e relógio — testados contra um PostgreSQL real (Testcontainers).

**Architecture:** O lado de escrita usa `AgendaDbContext` (EF Core, nomes snake_case) atrás de `IContactRepository`/`IUserRepository`/`IUnitOfWork`. O `UnitOfWork` traduz `DbUpdateConcurrencyException` e violação de índice único (SQLSTATE 23505) em `ConflictException` com mensagem por campo. O lado de leitura (`IContactQueries`) usa Dapper sobre `NpgsqlDataSource` com SQL parametrizado e whitelist de ordenação. A tabela `contact_audit_logs` já nasce na migration; o Worker do lote 5 a preenche. Até o lote 5, `IEventPublisher` é um publicador que só loga.

**Tech Stack:** .NET 10, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4, EFCore.NamingConventions 10.0.1, Microsoft.EntityFrameworkCore.Design 10.0.15, dotnet-ef 10.0.15 (tool local), Dapper 2.1.100, Microsoft.Extensions.Identity.Core 10.0.15 (`PasswordHasher<T>`), Microsoft.IdentityModel.JsonWebTokens 8.25.0; testes com xUnit, Shouldly, Testcontainers.PostgreSql 4.17.0 (`postgres:17-alpine`).

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5, 6.4, 6.7)

## Global Constraints

- Pacotes Microsoft/EF na linha **10.x** (não usar 11.0.0: o projeto é `net10.0`).
- Nomes de tabela/coluna em snake_case: `users`, `contacts`, `contact_audit_logs`.
- Índices únicos: `ix_contacts_user_id_email`, `ix_contacts_user_id_phone`, `ix_users_email` (nomes fixos — o `UnitOfWork` mapeia por eles).
- `Contact.Version` → coluna de sistema `xmin` (concorrência otimista, C7).
- Todo `DateTime` persistido é UTC (`timestamptz`).
- Mensagens de conflito (pt-BR, exatas):
  - `ix_contacts_user_id_email` → `"Você já possui um contato com este e-mail."`
  - `ix_contacts_user_id_phone` → `"Você já possui um contato com este telefone."`
  - `ix_users_email` → `"Já existe uma conta com este e-mail."`
  - concorrência → `"O contato foi alterado por outra operação. Recarregue e tente novamente."`
- SQL do Dapper sempre parametrizado; colunas de ordenação vêm de um dicionário fixo, nunca da entrada.
- JWT: HMAC-SHA256, claims `sub` (UserId), `email`, `name`, `jti`; validade padrão 60 min (U3); segredo com ≥ 32 bytes validado na inicialização.
- Testes de integração exigem Docker em execução.
- Herda as Global Constraints dos lotes 1 e 2.

## Review Focus

1. Busca com `%` ou `_` (ex.: `"100%"`) → tratada literalmente, não como curinga.
2. Busca só com letras (`"ana"`) → não pode casar todos os telefones (cláusula de telefone só entra se o termo tiver dígitos).
3. Duas edições concorrentes do mesmo contato, ou edição com `Version` antiga → `ConflictException`, nunca sobrescrita silenciosa.
4. Corrida em que dois creates passam pela pré-checagem → o índice único dispara e vira `ConflictException` com a mensagem do campo, não erro 500.
5. Login com e-mail inexistente custa o mesmo que senha errada (hash executado nos dois caminhos) — fecha o minor do lote 2.

---

## Estrutura de arquivos

```
backend/
├── .config/dotnet-tools.json                      # dotnet-ef 10.0.15
├── src/Agenda.Infrastructure/
│   ├── Agenda.Infrastructure.csproj
│   ├── DependencyInjection.cs                     # AddInfrastructure(IConfiguration)
│   ├── Persistence/
│   │   ├── AgendaDbContext.cs
│   │   ├── DesignTimeDbContextFactory.cs
│   │   ├── Configurations/UserConfiguration.cs  ContactConfiguration.cs  ContactAuditLogConfiguration.cs
│   │   ├── Audit/ContactAuditLog.cs               # entidade de infraestrutura (não é domínio)
│   │   ├── Repositories/ContactRepository.cs  UserRepository.cs
│   │   ├── UnitOfWork.cs
│   │   └── Migrations/…                           # gerado (InitialCreate)
│   ├── Queries/ContactQueries.cs                  # Dapper
│   ├── Security/PasswordHasherService.cs  JwtTokenService.cs  JwtOptions.cs
│   ├── Messaging/LoggingEventPublisher.cs         # provisório até o lote 5
│   └── Time/SystemDateTimeProvider.cs
└── tests/Agenda.Infrastructure.Tests/
    ├── PostgresFixture.cs                         # container + migrations + helpers
    ├── Persistence/MigrationTests.cs  ContactRepositoryTests.cs  UserRepositoryTests.cs  UnitOfWorkTests.cs
    ├── Queries/ContactQueriesTests.cs
    ├── Security/PasswordHasherServiceTests.cs  JwtTokenServiceTests.cs
    └── DependencyInjectionTests.cs
```

---

### Task 1: Projeto, `AgendaDbContext`, mapeamentos, migration e fixture de PostgreSQL

**Files:** Create: projeto Infrastructure + `Persistence/AgendaDbContext.cs`, `DesignTimeDbContextFactory.cs`, `Configurations/*`, `Audit/ContactAuditLog.cs`, `Migrations/*` (gerado), `.config/dotnet-tools.json`; projeto de testes + `PostgresFixture.cs`. Test: `Persistence/MigrationTests.cs`.

**Interfaces:**
- Consumes: `Contact`, `User`, value objects (lote 1).
- Produces:
  - `sealed class AgendaDbContext(DbContextOptions<AgendaDbContext> options) : DbContext` com `DbSet<User> Users`, `DbSet<Contact> Contacts`, `DbSet<ContactAuditLog> ContactAuditLogs`; `OnModelCreating` aplica as configurations do assembly.
  - `sealed class ContactAuditLog { Guid Id; Guid ContactId; Guid UserId; string Action; string Payload /* jsonb */; DateTime OccurredAt; }` (setters públicos; usado pelo Worker no lote 5).
  - Configurations: VOs via `HasConversion(v => v.Value, s => X.Create(s))`; `name` varchar(100), `email` varchar(150), `phone` varchar(11), `action` varchar(30); `Contact.Version` com `.IsRowVersion()` (Npgsql mapeia `uint` para `xmin`); `Ignore(DomainEvents)`; índices únicos com os nomes das Global Constraints; índice `ix_contact_audit_logs_user_id_contact_id_occurred_at`; FK `contacts.user_id → users.id` (cascade).
  - Registro do contexto: `UseNpgsql(cs).UseSnakeCaseNamingConvention()`.
  - `DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AgendaDbContext>` — connection string de `ConnectionStrings__Postgres` ou `Host=localhost;Database=agenda;Username=agenda;Password=agenda`.
  - `PostgresFixture : IAsyncLifetime` (xUnit collection `"postgres"`): sobe `postgres:17-alpine`, roda `Database.MigrateAsync()`; expõe `string ConnectionString`, `AgendaDbContext CreateContext()`, `NpgsqlDataSource DataSource`, `Task<User> CreateUserAsync(string? email = null)` (e-mail único por chamada, ex.: `user-{guid}@mail.com`).

- [ ] **Step 1: Scaffold**

```bash
cd backend
dotnet new classlib -n Agenda.Infrastructure -o src/Agenda.Infrastructure && rm src/Agenda.Infrastructure/Class1.cs
dotnet new xunit -n Agenda.Infrastructure.Tests -o tests/Agenda.Infrastructure.Tests && rm tests/Agenda.Infrastructure.Tests/UnitTest1.cs
dotnet sln Agenda.slnx add src/Agenda.Infrastructure tests/Agenda.Infrastructure.Tests
dotnet add src/Agenda.Infrastructure reference src/Agenda.Application
dotnet add src/Agenda.Infrastructure package Npgsql.EntityFrameworkCore.PostgreSQL --version 10.0.4
dotnet add src/Agenda.Infrastructure package EFCore.NamingConventions --version 10.0.1
dotnet add src/Agenda.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 10.0.15
dotnet add src/Agenda.Infrastructure package Dapper
dotnet add src/Agenda.Infrastructure package Microsoft.Extensions.Identity.Core --version 10.0.15
dotnet add src/Agenda.Infrastructure package Microsoft.IdentityModel.JsonWebTokens
dotnet add tests/Agenda.Infrastructure.Tests reference src/Agenda.Infrastructure
dotnet add tests/Agenda.Infrastructure.Tests package Shouldly
dotnet add tests/Agenda.Infrastructure.Tests package Testcontainers.PostgreSql
dotnet new tool-manifest && dotnet tool install dotnet-ef --version 10.0.15
```
`Microsoft.EntityFrameworkCore.Design` com `PrivateAssets=all`. Limpar `TargetFramework/Nullable/ImplicitUsings` dos csproj.

- [ ] **Step 2: Teste que falha** (`MigrationTests`, collection `"postgres"`)
  - `Migrations_criam_tabelas_e_indices_unicos` → consulta `pg_indexes` e verifica que existem `ix_contacts_user_id_email`, `ix_contacts_user_id_phone`, `ix_users_email` e as tabelas `users`, `contacts`, `contact_audit_logs`.
  - `Contato_faz_round_trip_com_value_objects_UTC_e_versao` → salva usuário + contato num contexto, lê em outro: `Name/Email/Phone` iguais, `CreatedAt.Kind == DateTimeKind.Utc`, `Version > 0`.
- [ ] **Step 3: Rodar e ver falhar** — `dotnet test backend/Agenda.slnx` → erro de compilação.
- [ ] **Step 4: Implementar** contexto, configurations, factory e fixture; gerar a migration:
  `dotnet ef migrations add InitialCreate -p src/Agenda.Infrastructure -o Persistence/Migrations` (a partir de `backend/`).
- [ ] **Step 5: Rodar** → PASS, 0 warnings. (Se o código gerado da migration disparar warnings, suprimir via `<NoWarn>` só na pasta `Migrations` com `.editorconfig` `generated_code = true`.)
- [ ] **Step 6: Commit** — `feat(infrastructure): adiciona AgendaDbContext, mapeamentos e migration inicial`

---

### Task 2: Repositórios e `UnitOfWork`

**Files:** Create: `Persistence/Repositories/ContactRepository.cs`, `UserRepository.cs`, `Persistence/UnitOfWork.cs`. Test: `ContactRepositoryTests.cs`, `UserRepositoryTests.cs`, `UnitOfWorkTests.cs`.

**Interfaces:**
- Consumes: `IContactRepository`, `IUserRepository`, `IUnitOfWork` (lote 2); `AgendaDbContext`, `PostgresFixture` (Task 1).
- Produces:
  - `sealed class ContactRepository(AgendaDbContext db) : IContactRepository` — `EmailInUseAsync`/`PhoneInUseAsync` filtram por `UserId` e excluem `exceptContactId`; `SetExpectedVersion` = `db.Entry(c).Property(x => x.Version).OriginalValue = version`.
  - `sealed class UserRepository(AgendaDbContext db) : IUserRepository`.
  - `sealed class UnitOfWork(AgendaDbContext db) : IUnitOfWork` — `DbUpdateConcurrencyException` → `ConflictException(<msg concorrência>)`; `DbUpdateException { InnerException: PostgresException { SqlState: "23505" } pg }` → `ConflictException` pela tabela de mensagens indexada por `pg.ConstraintName` (fallback `"Registro duplicado."`).

- [ ] **Step 1: Testes que falham** (todos na collection `"postgres"`, cada teste com usuário próprio via `CreateUserAsync`)
  - Contact repo: `Add_e_GetById`; `EmailInUse_considera_so_o_mesmo_usuario` (mesmo e-mail com outro usuário → `false`); `EmailInUse_ignora_o_proprio_contato` (`exceptContactId` = id → `false`); `PhoneInUse_detecta_duplicado`; `Remove_apaga`.
  - User repo: `GetByEmail_encontra_usuario`; `EmailExists`.
  - UoW: `Email_duplicado_no_indice_vira_Conflict_com_mensagem_do_campo` (dois contatos com o mesmo e-mail para o mesmo usuário adicionados direto, sem pré-checagem → mensagem de e-mail); idem `Telefone_duplicado…`; `Usuario_com_email_duplicado_vira_Conflict`; `Edicoes_concorrentes_viram_Conflict` (carrega o mesmo contato em dois contextos, altera e salva os dois → o segundo lança com a mensagem de concorrência); `Versao_esperada_antiga_vira_Conflict` (`SetExpectedVersion(c, c.Version - 1)` antes de salvar uma alteração).
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(infrastructure): adiciona repositórios EF e UnitOfWork com tradução de conflitos`

---

### Task 3: `ContactQueries` (Dapper)

**Files:** Create: `Queries/ContactQueries.cs`. Test: `Queries/ContactQueriesTests.cs`.

**Interfaces:**
- Consumes: `IContactQueries`, `GetContactsQuery`, `ContactDto`, `ContactHistoryEntryDto`, `PagedResult<T>` (lote 2); `PhoneNumber.Format` (lote 1).
- Produces: `sealed class ContactQueries(NpgsqlDataSource dataSource) : IContactQueries`.
  - Linhas lidas num record privado `ContactRow` (aliases explícitos no SQL, ex.: `created_at AS CreatedAt`, `xmin AS Version`) e convertidas em `ContactDto` com `PhoneFormatted = PhoneNumber.Format(Phone)`.
  - Busca: `term = Search?.Trim()`; se vazio, sem filtro. Senão `pattern = "%" + Escape(term) + "%"` (escapa `\`, `%`, `_`) e `digits` = só dígitos do termo:
    ```sql
    (name ILIKE @pattern ESCAPE '\' OR email ILIKE @pattern ESCAPE '\'
     OR (@digits <> '' AND phone LIKE @digitsPattern))
    ```
  - Ordenação: `ORDER BY is_favorite DESC, {coluna} {ASC|DESC}, id` com coluna de `{"name":"name","email":"email","createdAt":"created_at"}` (chave case-insensitive).
  - Paginação: `LIMIT @PageSize OFFSET (@Page - 1) * @PageSize`; total via `COUNT(*)` na mesma conexão (`QueryMultipleAsync`).
  - Histórico: `WHERE user_id = @userId AND contact_id = @contactId ORDER BY occurred_at, id`; `payload::text`.

- [ ] **Step 1: Testes que falham** (collection `"postgres"`; helper que cria N contatos via EF para um usuário novo)
  - `Lista_so_contatos_do_usuario`.
  - `Favoritos_vem_primeiro_depois_ordenacao` (`Bia` favorita, `Ana`, `Caio` → `Bia, Ana, Caio`).
  - `Ordena_por_email_desc`.
  - `Paginacao_retorna_total_e_pagina` (12 contatos, page 2, size 5 → 5 itens, `TotalCount == 12`, `TotalPages == 3`).
  - `Busca_por_nome_email_e_digitos_do_telefone` (`"ana"`, `"MAIL.COM"`, `"91234"`, `"(11) 9123"`).
  - `Busca_so_com_letras_nao_casa_por_telefone` (termo `"zz"` → 0 itens).
  - `Busca_com_curinga_e_literal` (`"%"` → 0 itens quando nenhum nome contém `%`).
  - `GetById_de_outro_usuario_retorna_null`; `GetById_preenche_telefone_formatado_e_versao`.
  - `Historico_filtra_por_usuario_e_ordena_por_data` (insere `ContactAuditLog`s direto pelo contexto).
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(infrastructure): adiciona consultas de contatos com Dapper`

---

### Task 4: Segurança e relógio (+ correção do tempo do login)

**Files:** Create: `Security/PasswordHasherService.cs`, `Security/JwtOptions.cs`, `Security/JwtTokenService.cs`, `Time/SystemDateTimeProvider.cs`. Modify: `src/Agenda.Application/Auth/Login/LoginHandler.cs`. Test: `Security/*Tests.cs`, `tests/Agenda.Application.Tests/Auth/LoginTests.cs`.

**Interfaces:**
- Produces:
  - `sealed class PasswordHasherService : IPasswordHasher` — usa `PasswordHasher<User>`; `Verify` é `true` para `Success` e `SuccessRehashNeeded`.
  - `sealed class JwtOptions { const string SectionName = "Jwt"; [Required] string Issuer; [Required] string Audience; [Required, MinLength(32)] string Secret; [Range(1, 1440)] int ExpirationMinutes = 60; }`
  - `sealed class JwtTokenService(IOptions<JwtOptions> options, IDateTimeProvider clock) : ITokenService` — `JsonWebTokenHandler.CreateToken(SecurityTokenDescriptor)`; `ExpiresAt = clock.UtcNow.AddMinutes(ExpirationMinutes)`; também `static TokenValidationParameters CreateValidationParameters(JwtOptions o)` (reutilizada pela API no lote 4).
  - `sealed class SystemDateTimeProvider : IDateTimeProvider` (`DateTime.UtcNow`).
  - `LoginHandler`: quando o usuário não existe (ou e-mail malformado), chamar `hasher.Hash(request.Password ?? "")` antes de lançar, igualando o custo ao de `Verify`.

- [ ] **Step 1: Testes que falham**
  - `PasswordHasherServiceTests`: `Hash_nao_e_a_senha_e_verifica` (`Verify(hash, "Senha123")` true; `"Errada123"` false).
  - `JwtTokenServiceTests`: `Token_tem_claims_e_expiracao` (lê com `JsonWebTokenHandler.ValidateTokenAsync` + `CreateValidationParameters` → válido; `sub == user.Id`, `email`, `name`; `ExpiresAt == clock + 60 min`); `Token_assinado_com_outra_chave_e_invalido`.
  - `LoginTests.Email_inexistente_executa_hash_para_igualar_tempo` → `Hasher.Received(1).Hash("Senha123")`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(infrastructure): adiciona hash de senha, JWT e relógio; iguala tempo do login`

---

### Task 5: `AddInfrastructure` + publicador provisório

**Files:** Create: `DependencyInjection.cs`, `Messaging/LoggingEventPublisher.cs`. Test: `DependencyInjectionTests.cs`.

**Interfaces:**
- Produces:
  - `static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)` — lê `ConnectionStrings:Postgres` (ausente → `InvalidOperationException` com mensagem clara); registra `NpgsqlDataSource` (singleton), `AgendaDbContext` (scoped), repositórios/`UnitOfWork`/`ContactQueries` (scoped), `IPasswordHasher`/`ITokenService`/`IDateTimeProvider` (singleton), `JwtOptions` com `ValidateDataAnnotations().ValidateOnStart()`, `IEventPublisher` → `LoggingEventPublisher` (singleton).
  - `sealed class LoggingEventPublisher(ILogger<LoggingEventPublisher> logger) : IEventPublisher` — loga tipo de cada evento; nunca lança.

- [ ] **Step 1: Testes que falham**
  - `Resolve_todos_os_ports` (configuração em memória com connection string do fixture e JWT válido; `ValidateOnBuild`; resolve `IContactRepository`, `IUserRepository`, `IUnitOfWork`, `IContactQueries`, `IPasswordHasher`, `ITokenService`, `IDateTimeProvider`, `IEventPublisher` num scope).
  - `Jwt_com_segredo_curto_falha_na_validacao` (`Secret = "curto"` → `IOptions<JwtOptions>.Value` lança `OptionsValidationException`).
  - `Sem_connection_string_lanca`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar a suíte inteira** — `dotnet test backend/Agenda.slnx` → todos PASS, 0 warnings.
- [ ] **Step 5: Commit** — `feat(infrastructure): registra serviços de infraestrutura via AddInfrastructure`
