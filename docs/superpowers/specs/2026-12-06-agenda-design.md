# Agenda de Contatos — Documento de Design

Data: 2026-12-06 · Prazo do desafio: 3 dias

## 1. Intenção

Desafio técnico de processo seletivo: CRUD de agenda (nome, e-mail, telefone) com backend .NET 6+ e frontend Vue.js. O teste é um balizador, não eliminatório, e o objetivo declarado é **mostrar habilidades**. Portanto o projeto deve cobrir todos os requisitos obrigatórios **e** todos os diferenciais, com código limpo e fácil de defender numa entrevista.

Toda a implementação é feita pelo Claude, em lotes pequenos (para não estourar o contexto da sessão).

## 2. Objetivos, não-objetivos e anti-objetivos

**Objetivos**
- Requisitos obrigatórios: regras de negócio e validações; repositórios, services, controllers, interfaces e DI; Entity Framework; libs acessórias (Dapper, Mapperly, FluentValidation); Swagger; código organizado; testes de backend; uso forte de componentes no front.
- Diferenciais: CQRS, autenticação JWT, RabbitMQ, testes no front, Dockerfiles + docker-compose.
- Subir tudo com um único `docker compose up`.
- Um README que explique a arquitetura e as decisões técnicas.

**Não-objetivos**
- Refresh token, recuperação de senha, confirmação de e-mail e papéis/permissões.
- Outbox pattern / garantia de entrega exatamente-uma-vez (citado no README como evolução).
- Deploy em nuvem, CI/CD e observabilidade avançada.
- Internacionalização (a UI fica só em pt-BR).

**Anti-objetivos (o que faria o projeto falhar mesmo funcionando)**
- Over-engineering que o candidato não consiga explicar: cada padrão precisa ter um motivo visível no código.
- Projeto que não sobe em máquina limpa seguindo o README.
- Testes decorativos que não testam regra de negócio.
- Dependências com licença comercial obrigatória.

## 3. Restrições

- .NET 10 (LTS), atendendo ao requisito ".NET 6 ou superior".
- Vue 3 + PrimeVue (sugestão do avaliador).
- Ambiente local: Arch Linux, com Node 26 já instalado. **O .NET SDK e o Docker precisam ser instalados** (`sudo pacman -S dotnet-sdk docker docker-compose`).
- Licenças: o MediatR (≥13) e o AutoMapper (≥15) passaram a exigir chave comercial. Fixar a **última versão livre** do MediatR (12.5.0). O AutoMapper 14.0.0 (última livre) tem 3 vulnerabilidades altas (GHSA-rvv3-g6hj-g44x, GHSA-6vhm-j9h7-f9gh, GHSA-gpwp-5797-mjff) corrigidas só nas versões comerciais → **substituído por Mapperly** (Apache 2.0, gerado em compilação). Decisão do usuário em 2026-12-06. Usar **Shouldly** em vez de FluentAssertions (v8 comercial).

## 4. Abordagens consideradas

| Abordagem | Prós | Contras |
|---|---|---|
| **1. Clean Architecture + CQRS + todos os diferenciais** ✅ escolhida | Cobre todos os requisitos e diferenciais e tem separação clara de camadas | Mais código e mais peças para explicar |
| 2. API em camadas clássica (um projeto) | Simples e rápida | Não toca nenhum diferencial; fica abaixo do potencial |
| 3. Vertical Slice | Moderna e enxuta | Esconde "repositórios/services/interfaces" que o enunciado pede |

**Escolha:** abordagem 1, aprovada pelo usuário.

## 5. Regras de negócio (definidas pelo Claude; o enunciado deixa a cargo do candidato)

**Usuário / autenticação**
- U1. Cadastro com nome, e-mail e senha. O e-mail é único no sistema.
- U2. A senha tem no mínimo 8 caracteres, com ao menos 1 maiúscula, 1 minúscula e 1 dígito. Ela é armazenada como hash (`PasswordHasher<T>` do ASP.NET Core Identity, sem o restante do Identity).
- U3. O login devolve um JWT com validade de 60 min. Todas as rotas de contatos exigem o token.
- U4. O registro também devolve o token (o usuário entra direto após se cadastrar). Um login inválido responde 401 com mensagem genérica, sem revelar se o e-mail existe.

**Contato**
- C1. **Isolamento:** cada usuário só vê e altera os próprios contatos. O acesso ao contato de outro usuário responde 404 (não 403, para não revelar que o contato existe).
- C2. **Nome:** obrigatório, de 3 a 100 caracteres, apenas letras (com acento), espaços, apóstrofo e hífen. Espaços duplicados e das pontas são removidos.
- C3. **E-mail:** obrigatório, formato válido, máx. 150 caracteres, armazenado em minúsculas.
- C4. **Telefone:** obrigatório, padrão brasileiro. Armazena-se só os dígitos: 10 (fixo) ou 11 (celular). O DDD fica entre 11 e 99 e não pode terminar em 0. O celular (11 dígitos) começa com 9 após o DDD. A exibição é formatada: `(11) 91234-5678`.
- C5. **Unicidade por usuário:** um mesmo usuário não pode ter dois contatos com o mesmo e-mail nem dois com o mesmo telefone (409 Conflict). Usuários diferentes podem.
- C6. **Favorito:** campo booleano opcional, com marcar e desmarcar dedicado. Os favoritos aparecem primeiro na ordenação padrão.
- C7. **Concorrência otimista:** a edição envia a versão lida. Se o registro mudou nesse meio-tempo, a resposta é 409 (coluna `xmin` do Postgres).
- C8. **Exclusão:** física (hard delete). O histórico de auditoria permanece.
- C9. **Listagem:** paginada (padrão 10, máx. 50 por página), com busca textual em nome/e-mail/telefone (para o telefone, o termo é comparado só pelos dígitos) e ordenação por nome, e-mail ou data de criação.
- C10. **Auditoria:** criar, editar, favoritar e excluir publicam um evento no RabbitMQ. O worker consome e grava em `contact_audit_logs`. O usuário consulta o histórico de um contato.

As regras C2–C5 são validadas no **domínio** (invariantes) e no **FluentValidation** (mensagens amigáveis). O front espelha C2–C4 para dar feedback imediato.

## 6. Arquitetura

### 6.1 Estrutura da solução

```
agenda-contatos/
├── backend/
│   ├── Agenda.sln
│   ├── src/
│   │   ├── Agenda.Domain/          # entidades, value objects, exceções e eventos de domínio — sem dependências
│   │   ├── Agenda.Application/     # CQRS (MediatR), DTOs, validators, mapeamentos, interfaces (ports)
│   │   ├── Agenda.Infrastructure/  # EF Core (DbContext, repositórios, migrations), Dapper (queries), JWT, hasher, publisher RabbitMQ
│   │   ├── Agenda.Api/             # controllers, middleware de erros, Swagger, DI, auth
│   │   └── Agenda.Worker/          # consumidor RabbitMQ → grava auditoria
│   └── tests/
│       ├── Agenda.Domain.Tests/
│       ├── Agenda.Application.Tests/
│       └── Agenda.Api.IntegrationTests/
├── frontend/                       # Vue 3 + Vite + TS + PrimeVue
├── docker-compose.yml
├── docs/
└── README.md
```

Dependências: `Domain ← Application ← Infrastructure ← Api/Worker`. Api e Worker dependem de Application e Infrastructure. Domain não depende de nada.

### 6.2 Domínio
- `User` (Id, Name, Email, PasswordHash, CreatedAt).
- `Contact` (Id, UserId, Name, Email, Phone, IsFavorite, CreatedAt, UpdatedAt, Version), com construtor/fábrica e métodos `Update(...)` e `ToggleFavorite()` que validam as invariantes.
- Value objects `PersonName`, `EmailAddress` e `PhoneNumber`, que normalizam e validam (C2–C4).
- Exceções de domínio: `DomainValidationException`, `NotFoundException`, `ConflictException`.
- Eventos: `ContactCreated`, `ContactUpdated`, `ContactFavoriteToggled` e `ContactDeleted`.

### 6.3 Application (CQRS)
- **Commands** (escrita via repositórios EF): `RegisterUser`, `Login`, `CreateContact`, `UpdateContact`, `ToggleFavorite`, `DeleteContact`.
- **Queries** (leitura via Dapper): `GetContacts` (paginada/busca/ordenação), `GetContactById`, `GetContactHistory`.
- **Pipeline behaviors do MediatR:** `ValidationBehavior` (roda os validators do FluentValidation) e `LoggingBehavior`.
- **Interfaces (ports):** `IContactRepository`, `IUserRepository`, `IUnitOfWork`, `IContactQueries`, `IPasswordHasher`, `ITokenService`, `ICurrentUser`, `IEventPublisher` e `IDateTimeProvider`.
- **Mapperly:** entidade → DTO (`ContactDto` com telefone formatado), via mappers estáticos gerados em compilação (mapeamento incompleto vira erro de build).
- **Services:** `ContactService` e `AuthService`? **Não.** Os handlers são os casos de uso. Os "services" do enunciado ficam representados pelos serviços de infraestrutura (`TokenService`, `PasswordHasherService` e `RabbitMqEventPublisher`) atrás de interfaces. O README explica essa decisão.

### 6.4 Infrastructure
- EF Core + Npgsql: `AgendaDbContext`, configurações Fluent API, índices únicos `(UserId, Email)` e `(UserId, Phone)` em contacts e `Email` em users, `xmin` como token de concorrência e migrations versionadas.
- Dapper: `ContactQueries`, com SQL parametrizado e ILIKE para a busca e whitelist para a ordenação (evita SQL injection).
- `RabbitMqEventPublisher`: usa `RabbitMQ.Client` direto (sem MassTransit, cujas versões novas são comerciais), com exchange `agenda.contacts` (topic) e mensagens JSON. A publicação acontece **após** o commit. Uma falha de publicação é logada e não derruba a request (trade-off documentado; a evolução seria o outbox).

### 6.5 Api
- Controllers `AuthController` (`POST /api/auth/register` e `POST /api/auth/login`) e `ContactsController` (`GET /api/contacts`, `GET /{id}`, `POST`, `PUT /{id}`, `PATCH /{id}/favorite`, `DELETE /{id}` e `GET /{id}/history`).
- Middleware global de exceções → ProblemDetails (RFC 7807): 400 com erros por campo, 401, 404 e 409.
- Swagger (Swashbuckle) com esquema Bearer, comentários XML e exemplos.
- CORS liberado para a origem do front, health check em `/health` e migrations aplicadas na inicialização (ambiente de desenvolvimento/compose).

### 6.6 Worker
- `BackgroundService` que consome a fila `agenda.contacts.audit` (bind em `contact.*`), grava em `contact_audit_logs` (Id, ContactId, UserId, Action, Payload JSON, OccurredAt) e faz ack manual. Mensagens inválidas vão para a dead-letter queue.

### 6.7 Testes de backend
- **Domain.Tests (xUnit + Shouldly):** value objects e invariantes de `Contact`, com casos-limite de C2–C4.
- **Application.Tests (xUnit + NSubstitute + Shouldly):** handlers (sucesso, duplicidade, não encontrado, isolamento por usuário), validators e `ValidationBehavior`.
- **Api.IntegrationTests:** `WebApplicationFactory` + **Testcontainers (PostgreSQL)**, cobrindo o fluxo completo (registro → login → CRUD) e verificando 401/404/409. O publisher é substituído por um fake.
- Cobertura com coverlet + ReportGenerator. Meta: ≥ 80% em Domain + Application.

### 6.8 Frontend
- **Stack:** Vue 3 (Composition API, `<script setup>`), Vite, TypeScript, PrimeVue 4 (tema Aura), PrimeIcons, Pinia, Vue Router, Axios e Zod (validação espelhando o backend).
- **Páginas:** `LoginPage`, `RegisterPage` e `ContactsPage`.
- **Componentes:**
  - Layout: `AppLayout` e `AppHeader` (usuário + logout).
  - Formulários de autenticação: `LoginForm` e `RegisterForm`.
  - Contatos: `ContactToolbar` (busca com debounce + botão novo), `ContactTable` (DataTable paginada no servidor, ordenação, ações), `ContactFormDialog` (criar/editar), `PhoneInput` (InputMask) e `FavoriteToggle`.
  - Histórico e confirmação: `ContactHistoryDrawer` (timeline de auditoria) e `ConfirmDelete` (ConfirmDialog).
- **Infra do front:**
  - Cliente Axios com interceptor que injeta o token, desloga em 401 e mapeia ProblemDetails para erros por campo.
  - Composable `useContacts`.
  - Guard de rota para as páginas autenticadas.
  - Toasts de sucesso/erro.
- **Testes (Vitest + @vue/test-utils):** validação Zod/telefone, `ContactFormDialog` (erros e submit), `ContactTable` (renderização/eventos), store de auth e interceptor.

### 6.9 Docker
- Dockerfiles multi-stage: `backend/src/Agenda.Api`, `backend/src/Agenda.Worker` e `frontend` (build → nginx, com proxy de `/api` para a API).
- `docker-compose.yml`: `postgres:17`, `rabbitmq:4-management`, `api`, `worker` e `web`, com healthchecks e `depends_on` com `condition: service_healthy`.
- `.env.example` com a string de conexão, o segredo JWT e as credenciais do RabbitMQ.

## 7. Plano de lotes (detalhado depois no plano de implementação)

1. Solução .NET + Domain (+ testes de domínio)
2. Application: CQRS, validators, mapeamentos e behaviors (+ testes)
3. Infrastructure: EF Core, migrations, Dapper, JWT e hasher
4. Api: controllers, middleware de erros, Swagger e auth
5. RabbitMQ: publisher + Worker de auditoria
6. Testes de integração (Testcontainers) + relatório de cobertura
7. Front: scaffold, PrimeVue, router, auth (login/registro)
8. Front: componentes de contatos e histórico
9. Front: testes Vitest
10. Dockerfiles, compose e README final

Cada lote termina compilando e com os testes passando.

## 8. Decisões do Claude (para revisão)

- .NET 10, PostgreSQL 17 e RabbitMQ 4.
- Regras de negócio C1–C10 e U1–U3.
- Handlers como casos de uso, sem uma camada extra de "Service" para contatos.
- `RabbitMQ.Client` puro em vez de MassTransit, e MediatR 12.5.0 (livre) e Mapperly no lugar do AutoMapper (vulnerável/comercial).
- Hard delete, mantendo o histórico.
- Testes de integração exigem Docker (Testcontainers).
- Publicação de eventos sem outbox (trade-off documentado).

## 9. Fica a critério do implementador

- Nomes internos, mensagens de erro exatas e layout visual fino.
- Estrutura de pastas interna do front (`src/components/contacts/...` etc.).
- Seeds de dados de exemplo (opcional, bom para demo).
