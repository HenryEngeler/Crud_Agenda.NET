# Lote 5 — Mensageria (RabbitMQ + Worker de auditoria) — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Publicar os eventos de domínio da API no RabbitMQ e consumi-los num Worker separado que grava o histórico (`contact_audit_logs`) sem duplicar em reentregas, mandando mensagens inválidas para uma dead-letter queue — testado contra RabbitMQ e PostgreSQL reais.

**Architecture:** Toda a lógica de mensageria fica em `Agenda.Infrastructure/Messaging` (publisher, topologia, gravador de auditoria e o `BackgroundService` consumidor), testável no projeto de testes existente. `Agenda.Worker` é só um host fino que registra persistência + mensageria + o consumidor. Cada mensagem leva um `MessageId` (Guid v7) que vira o `id` da linha de auditoria; o insert usa `ON CONFLICT (id) DO NOTHING`, então reentregas não duplicam. A publicação continua após o commit e nunca derruba a request (falha é logada).

**Tech Stack:** RabbitMQ.Client 7.3.0 (API assíncrona: `IConnection`/`IChannel`, publisher confirms), Microsoft.Extensions.Hosting 10.0.15 (Worker), Testcontainers.RabbitMq 4.17.0 (`rabbitmq:4-management-alpine`).

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 — C10, 6.4, 6.6)

## Global Constraints

- Topologia (nomes exatos, tudo `durable`):
  - exchange `agenda.contacts` (topic);
  - fila `agenda.contacts.audit` ligada com `contact.*`, argumento `x-dead-letter-exchange = agenda.contacts.dlx`;
  - exchange `agenda.contacts.dlx` (fanout) → fila `agenda.contacts.audit.dlq`.
- Rotas/ações por evento: `ContactCreated` → `contact.created` / `Created`; `ContactUpdated` → `contact.updated` / `Updated`; `ContactFavoriteToggled` → `contact.favorite-toggled` / `FavoriteToggled`; `ContactDeleted` → `contact.deleted` / `Deleted`.
- Mensagem: corpo = evento em JSON camelCase (`JsonSerializerDefaults.Web`); propriedades `MessageId` (Guid v7, string), `Type` (ação), `ContentType = application/json`, `DeliveryMode = Persistent`, `Timestamp`.
- Configuração `RabbitMq`: `HostName`, `Port` (5672), `UserName`, `Password`, `VirtualHost` (`/`). Sem `RabbitMq:HostName` → `LoggingEventPublisher` (API roda sem broker em dev) com log `Warning` na inicialização.
- Consumidor: `prefetch` 10; ack manual. Mensagem malformada (JSON inválido, sem `MessageId`, ação desconhecida, campos obrigatórios ausentes) → `BasicNack(requeue: false)` → DLQ. Falha transitória (ex.: banco fora) → `BasicNack(requeue: true)` após espera de 2 s.
- O Worker **não** depende de JWT: `AddInfrastructure` é dividido em `AddPersistence`, `AddSecurity` e `AddMessaging` (a API continua chamando `AddInfrastructure`, que chama os três).
- Herda as Global Constraints dos lotes 1–4.

## Review Focus

1. Mesma mensagem entregue duas vezes (reentrega após falha de ack) → uma única linha de auditoria.
2. Mensagem malformada → vai para a DLQ e não trava a fila (as seguintes continuam sendo processadas).
3. Broker fora do ar na hora de publicar → a request da API continua 2xx; nada lança.
4. Banco fora do ar no Worker → mensagem volta para a fila (não é perdida nem vai para a DLQ).
5. Worker sobe antes do broker/banco estar pronto → tenta reconectar em vez de encerrar o processo.

---

## Estrutura de arquivos

```
backend/src/Agenda.Infrastructure/
├── DependencyInjection.cs                      # AddInfrastructure = AddPersistence + AddSecurity + AddMessaging
└── Messaging/
    ├── RabbitMqOptions.cs
    ├── RabbitMqTopology.cs                      # nomes + DeclareAsync(IChannel)
    ├── RabbitMqConnection.cs                    # conexão única, lazy, com retry; IAsyncDisposable
    ├── ContactEventRoutes.cs                    # IDomainEvent → (routingKey, action)
    ├── RabbitMqEventPublisher.cs
    ├── LoggingEventPublisher.cs                 # (já existe)
    ├── ContactAuditWriter.cs                    # parse + insert idempotente
    └── AuditConsumerService.cs                  # BackgroundService
backend/src/Agenda.Worker/
├── Agenda.Worker.csproj  Program.cs  appsettings.json  appsettings.Development.json
backend/tests/Agenda.Infrastructure.Tests/
├── MessagingFixture.cs                          # Postgres + RabbitMQ (collection "messaging")
└── Messaging/RabbitMqEventPublisherTests.cs  ContactAuditWriterTests.cs  AuditConsumerServiceTests.cs
```

---

### Task 1: Divisão do DI, topologia, rotas e `RabbitMqEventPublisher`

**Files:** Modify: `DependencyInjection.cs`. Create: `Messaging/RabbitMqOptions.cs`, `RabbitMqTopology.cs`, `RabbitMqConnection.cs`, `ContactEventRoutes.cs`, `RabbitMqEventPublisher.cs`; test `MessagingFixture.cs`, `Messaging/RabbitMqEventPublisherTests.cs`; Modify test `DependencyInjectionTests.cs`.

**Interfaces:**
- Consumes: `IEventPublisher`, eventos de domínio (lotes 1–2).
- Produces:
  - `static IServiceCollection AddPersistence(this IServiceCollection, IConfiguration)`, `AddSecurity(…)`, `AddMessaging(…)`; `AddInfrastructure` chama os três.
  - `sealed class RabbitMqOptions { const string SectionName = "RabbitMq"; string? HostName; int Port = 5672; string UserName = "guest"; string Password = "guest"; string VirtualHost = "/"; }`
  - `static class RabbitMqTopology { const string Exchange = "agenda.contacts"; const string AuditQueue = "agenda.contacts.audit"; const string DeadLetterExchange = "agenda.contacts.dlx"; const string DeadLetterQueue = "agenda.contacts.audit.dlq"; const string AuditBinding = "contact.*"; static Task DeclareAsync(IChannel channel, CancellationToken ct); }`
  - `sealed class RabbitMqConnection(IOptions<RabbitMqOptions>, ILogger<RabbitMqConnection>) : IAsyncDisposable { Task<IConnection> GetAsync(CancellationToken ct); }` — cria uma vez (thread-safe com `SemaphoreSlim`), `AutomaticRecoveryEnabled = true`; `ClientProvidedName` = nome do processo.
  - `static class ContactEventRoutes { static (string RoutingKey, string Action) For(IDomainEvent e); static IReadOnlySet<string> Actions; }` — lança `ArgumentOutOfRangeException` para evento desconhecido.
  - `sealed class RabbitMqEventPublisher(RabbitMqConnection, ILogger<RabbitMqEventPublisher>, IDateTimeProvider) : IEventPublisher` — abre canal com publisher confirms, declara a topologia, publica cada evento; qualquer exceção → `LogError` e retorna normalmente.

- [ ] **Step 1: Testes que falham**
  - `MessagingFixture : IAsyncLifetime` (collection `"messaging"`): `PostgreSqlContainer` (migrado) + `RabbitMqContainer("rabbitmq:4-management-alpine")`; expõe `RabbitMqOptions Options`, `Task<IChannel> OpenChannelAsync()`, `AgendaDbContext CreateContext()`, `NpgsqlDataSource DataSource`.
  - `RabbitMqEventPublisherTests.Publica_evento_na_fila_de_auditoria_com_metadados` — publica `ContactCreated`; `BasicGetAsync(AuditQueue)` → `RoutingKey == "contact.created"`, `BasicProperties.Type == "Created"`, `MessageId` é Guid, `Persistent == true`, corpo contém `"contactId"` com o id.
  - `Publica_os_quatro_tipos_com_as_rotas_certas` — os 4 eventos → 4 mensagens com as routing keys das Global Constraints.
  - `Broker_indisponivel_nao_lanca` — opções com `Port` errado; `PublishAsync` completa sem exceção.
  - `DependencyInjectionTests`: `Sem_RabbitMq_usa_LoggingEventPublisher`; `Com_RabbitMq_usa_RabbitMqEventPublisher` (só configurar `RabbitMq:HostName`; resolver não conecta).
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS (incluindo os testes antigos de DI).
- [ ] **Step 5: Commit** — `feat(messaging): publica eventos de contato no RabbitMQ`

---

### Task 2: `ContactAuditWriter` (insert idempotente)

**Files:** Create: `Messaging/ContactAuditWriter.cs`. Test: `Messaging/ContactAuditWriterTests.cs`.

**Interfaces:**
- Consumes: `AgendaDbContext`, `ContactEventRoutes.Actions` (Task 1).
- Produces:
  - `sealed class InvalidAuditMessageException(string reason) : Exception`
  - `sealed class ContactAuditWriter(AgendaDbContext db) { Task<bool> WriteAsync(string? messageId, string? action, ReadOnlyMemory<byte> body, CancellationToken ct); }` — valida (`messageId` Guid, `action` ∈ `Actions`, corpo JSON objeto com `contactId`/`userId` Guid e `occurredAt` data) senão lança `InvalidAuditMessageException`; insere com SQL parametrizado `INSERT … VALUES (…, @payload::jsonb, …) ON CONFLICT (id) DO NOTHING`; retorna `true` se inseriu, `false` se já existia. `OccurredAt` convertido para UTC.

- [ ] **Step 1: Testes que falham** (collection `"messaging"`)
  - `Grava_linha_com_campos_do_evento` (ação, contactId, userId, occurredAt UTC, payload jsonb contendo `"name"`).
  - `Mesma_mensagem_duas_vezes_grava_uma_linha` (segunda chamada retorna `false`; `COUNT(*) == 1`).
  - Theory `Mensagem_invalida_lanca`: corpo `"nao é json"`; `messageId` `"abc"`; ação `"Hacked"`; corpo `{}`; corpo sem `occurredAt`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(messaging): grava auditoria de contatos de forma idempotente`

---

### Task 3: `AuditConsumerService` (consumidor com DLQ e retry)

**Files:** Create: `Messaging/AuditConsumerService.cs`. Test: `Messaging/AuditConsumerServiceTests.cs`.

**Interfaces:**
- Consumes: `RabbitMqConnection`, `RabbitMqTopology`, `ContactAuditWriter` (scoped, um scope por mensagem).
- Produces: `sealed class AuditConsumerService(RabbitMqConnection, IServiceScopeFactory, ILogger<AuditConsumerService>) : BackgroundService` — em `ExecuteAsync`: laço de conexão com retry (espera 5 s entre tentativas, até o cancelamento); declara topologia; `BasicQos(0, 10, false)`; `AsyncEventingBasicConsumer`; por mensagem: `InvalidAuditMessageException` → nack sem requeue (log `Warning`); outras exceções → `Task.Delay(2s)` + nack com requeue (log `Error`); sucesso → ack. Registra `AddScoped<ContactAuditWriter>()` em `AddMessaging`.

- [ ] **Step 1: Testes que falham** (collection `"messaging"`; o teste sobe um `ServiceProvider` com `AddPersistence` + `AddMessaging` apontando para os containers, inicia o `AuditConsumerService` com `StartAsync` e o para no fim; helper `WaitUntilAsync(Func<Task<bool>>, 10 s)`)
  - `Evento_publicado_vira_linha_de_auditoria` (publica via `RabbitMqEventPublisher` → linha aparece).
  - `Mensagem_invalida_vai_para_dlq_e_a_proxima_e_processada` (publica corpo `"lixo"` com `MessageId` válido e `Type = "Created"` direto no exchange, depois um evento válido → DLQ recebe 1 mensagem e a linha do válido aparece).
  - `Reentrega_da_mesma_mensagem_nao_duplica` (publica duas vezes os mesmos bytes e `MessageId` → após processar ambas, `COUNT == 1`).
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(messaging): consome eventos e grava auditoria com DLQ e retry`

---

### Task 4: Host `Agenda.Worker` + verificação ponta a ponta

**Files:** Create: projeto `backend/src/Agenda.Worker` (`Program.cs`, `appsettings*.json`). Modify: `Agenda.Api/appsettings.json` (seção `RabbitMq` com `HostName = localhost`, usuário/senha `agenda`).

**Interfaces:**
- Produces: `Program.cs` — `Host.CreateApplicationBuilder`; `AddPersistence(config)`, `AddMessaging(config)`, `AddHostedService<AuditConsumerService>()`. `appsettings.json` com `ConnectionStrings:Postgres` e `RabbitMq` locais (`agenda`/`agenda`).

- [ ] **Step 1: Scaffold** — `dotnet new worker -n Agenda.Worker -o src/Agenda.Worker`, remover `Worker.cs`, referenciar Infrastructure, adicionar à solução.
- [ ] **Step 2: Verificação manual** (sem teste automatizado: o host só compõe peças já testadas): subir `postgres:17-alpine` e `rabbitmq:4-management-alpine` com usuário `agenda`; rodar API e Worker; registrar, criar, editar, favoritar e excluir um contato via `curl`; `GET /api/contacts/{id}/history` → `Created, Updated, FavoriteToggled, Deleted`. Parar o Worker, criar outro contato, religar → histórico aparece (mensagem ficou na fila).
- [ ] **Step 3: Rodar a suíte inteira** — `dotnet test backend/Agenda.slnx` → PASS, 0 warnings.
- [ ] **Step 4: Commit** — `feat(worker): adiciona host do Worker de auditoria`
