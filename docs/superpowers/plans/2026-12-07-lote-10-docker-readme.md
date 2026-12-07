# Lote 10 — Docker, compose e README final — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Subir o sistema inteiro (Postgres, RabbitMQ, API, Worker, front) com um único `docker compose up` numa máquina limpa, e entregar o README que explica como rodar, a arquitetura e as decisões técnicas.

**Architecture:** Três Dockerfiles multi-stage: API e Worker (SDK → runtime, Alpine) com contexto em `backend/`; front com contexto em `frontend/` (Node build → nginx, que serve o SPA e repassa `/api` para a API). O compose orquestra tudo com healthchecks e `depends_on: service_healthy`. As credenciais vêm de variáveis com padrão local, documentadas em `.env.example`. O Worker passa a falhar com uma mensagem clara quando o RabbitMQ não está configurado.

**Tech Stack:** Docker 29 / Compose v5; `mcr.microsoft.com/dotnet/sdk:10.0-alpine`, `aspnet:10.0-alpine`, `runtime:10.0-alpine`; `node:24-alpine`; `nginx:1.29-alpine`; `postgres:17-alpine`; `rabbitmq:4-management-alpine`.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (§6.9 Docker, §2 critérios: "subir tudo com um único `docker compose up`", "README que explique a arquitetura e as decisões técnicas", falha = "projeto que não sobe em máquina limpa seguindo o README").

## Global Constraints

- `docker compose up --build` na raiz, **sem `.env`**, sobe tudo funcionando (padrões locais no compose). `.env.example` documenta como trocar.
- Nenhum segredo real versionado; `.env` continua no `.gitignore`. O segredo JWT padrão do compose tem nome que deixa claro que é local (`troque-este-segredo-local-...`, ≥ 32 caracteres).
- Portas no host (sobrescrevíveis): front `8080`, API/Swagger `5080`, painel RabbitMQ `15672`. Postgres e AMQP **não** são publicados (evita conflito com serviços locais).
- Containers .NET rodam como usuário não-root (`USER $APP_UID`).
- README e mensagens em pt-BR.
- Commits terminam com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Sem push.
- Nunca `pkill`/`pgrep -f`; derrubar a stack com `docker compose down -v`.

## Decisões deste lote

- **Sem ForwardedHeaders.** Nada na API usa o IP do cliente nem o esquema da requisição (sem redirect HTTPS, sem URLs absolutas). Confiar em `X-Forwarded-*` sem uso só abre espaço para falsificação. Fica fora (YAGNI); o README cita.
- **Connection string montada no compose** a partir de `POSTGRES_DB/USER/PASSWORD` — uma fonte só para o Postgres e para API/Worker.
- **Worker sem healthcheck HTTP** (não expõe porta). Ele depende de `rabbitmq` saudável e de `api` saudável (a API aplica as migrations na inicialização) e tem `restart: unless-stopped`.
- **Roteiro Playwright continua fora do repositório** (exigiria Playwright + navegador como dependência). É usado aqui só como verificação.

## Review Focus

1. Clone limpo, sem `.env` e sem nada compilado: `docker compose up --build` precisa subir tudo saudável (nada dependendo de `bin/`, `obj/`, `node_modules/` ou `dist/` locais — `.dockerignore`).
2. Atualizar a página numa rota do SPA (`/login`, `/register`, `/rota-inexistente`) no nginx deve servir o `index.html`, não 404; `index.html` sem cache longo.
3. Ordem de inicialização: API antes do Postgres pronto, Worker antes das migrations → evitado por `depends_on: condition: service_healthy`; a API saudável implica migrations aplicadas.
4. JWT no container: `appsettings.Development.json` não vale em Production; se o segredo não chegar por variável, a API deve falhar ao subir com erro de validação claro — não subir com segredo vazio.
5. Erros da API atravessando o nginx: 401/409/422 com ProblemDetails chegam intactos ao front (sem página de erro do nginx), e 502 (API fora) cai na mensagem "Não foi possível conectar ao servidor.".

---

### Task 1: Worker falha com mensagem clara sem RabbitMQ

**Files:**
- Modify: `backend/src/Agenda.Infrastructure/DependencyInjection.cs`
- Modify: `backend/src/Agenda.Worker/Program.cs`
- Test: `backend/tests/Agenda.Infrastructure.Tests/DependencyInjectionTests.cs`

**Interfaces:**
- Produces: `public static IServiceCollection AddAuditWorker(this IServiceCollection services, IConfiguration configuration)` — exige `RabbitMq:HostName`; registra `AddPersistence` + `AddMessaging` + `AddHostedService<AuditConsumerService>()`.

- [ ] **Step 1: Testes (falham: método não existe)**
  - `AddAuditWorker_sem_HostName_falha_com_mensagem_clara`: settings válidos sem `RabbitMq:HostName` → `InvalidOperationException` com mensagem exata `"RabbitMq:HostName não configurado: o Worker de auditoria precisa do RabbitMQ."`.
  - `AddAuditWorker_com_HostName_registra_o_consumidor`: com `RabbitMq:HostName = "localhost"` → `ServiceProvider` (ValidateOnBuild) resolve `IEnumerable<IHostedService>` contendo um `AuditConsumerService` e resolve `ContactAuditWriter` num escopo.
- [ ] **Step 2:** `dotnet test backend/tests/Agenda.Infrastructure.Tests --filter AddAuditWorker` → FAIL (compilação).
- [ ] **Step 3:** Implementar `AddAuditWorker`; `Program.cs` do Worker passa a chamar só ele.
- [ ] **Step 4:** Mesmo filtro → PASS; `dotnet test backend/Agenda.slnx` → tudo verde.
- [ ] **Step 5: Commit** — `fix(worker): mensagem clara quando o RabbitMQ não está configurado`

### Task 2: Dockerfiles da API e do Worker

**Files:**
- Create: `backend/src/Agenda.Api/Dockerfile`, `backend/src/Agenda.Worker/Dockerfile`, `backend/.dockerignore`

- [ ] **Step 1:** Dockerfiles multi-stage com contexto `backend/`:
  - build (`sdk:10.0-alpine`): copiar `Directory.Build.props`, `Agenda.slnx` e só os `.csproj` de `src/` → `dotnet restore` do projeto (camada de cache) → copiar `src/` → `dotnet publish -c Release -o /app --no-restore`.
  - final: API em `aspnet:10.0-alpine` (`EXPOSE 8080`, `HEALTHCHECK` com `wget -qO- http://127.0.0.1:8080/health`), Worker em `runtime:10.0-alpine`; ambos `USER $APP_UID`, `ENTRYPOINT ["dotnet", "Agenda.<X>.dll"]`.
  - `.dockerignore`: `**/bin`, `**/obj`, `tests/`, `coverage/`, `**/*.user`, `.vs/`.
- [ ] **Step 2:** `docker build -f backend/src/Agenda.Api/Dockerfile backend` e o do Worker → sucesso. Rodar a imagem da API sem `Jwt__Secret` → sai com erro de validação mencionando `Secret` (Review Focus 4).
- [ ] **Step 3: Commit** — `build(docker): imagens da API e do Worker`

### Task 3: Imagem do front (nginx)

**Files:**
- Create: `frontend/Dockerfile`, `frontend/nginx.conf`, `frontend/.dockerignore`

- [ ] **Step 1:**
  - Dockerfile: build em `node:24-alpine` (`npm ci` → `npm run build`), final em `nginx:1.29-alpine` com `dist/` em `/usr/share/nginx/html` e o `nginx.conf`; `HEALTHCHECK` com `wget -qO- http://127.0.0.1/`.
  - `nginx.conf`: `location /api/` → `proxy_pass http://api:8080` (sem reescrever o caminho; repassa `Host`, `X-Forwarded-For`, `X-Forwarded-Proto`; sem `proxy_intercept_errors`); `location /assets/` com cache de 1 ano `immutable`; `location /` com `try_files $uri $uri/ /index.html` e `Cache-Control: no-cache`; `gzip on` para js/css/json/svg.
  - `.dockerignore`: `node_modules`, `dist`, `coverage`, `.vite`, `*.log`.
- [ ] **Step 2:** `docker build frontend` → sucesso.
- [ ] **Step 3: Commit** — `build(docker): imagem do front com nginx`

### Task 4: docker-compose e `.env.example`

**Files:**
- Create: `docker-compose.yml`, `.env.example`

- [ ] **Step 1:** `docker-compose.yml` com os serviços:
  - `postgres` (`postgres:17-alpine`, volume `pgdata`, healthcheck `pg_isready -U $$POSTGRES_USER -d $$POSTGRES_DB`).
  - `rabbitmq` (`rabbitmq:4-management-alpine`, healthcheck `rabbitmq-diagnostics -q ping`, painel em `${RABBITMQ_MANAGEMENT_PORT:-15672}`).
  - `api` (build da Task 2; `ConnectionStrings__Postgres` montada com `Host=postgres`; `Jwt__Secret`; `RabbitMq__HostName=rabbitmq` e credenciais; porta `${API_PORT:-5080}:8080`; depende de `postgres` e `rabbitmq` saudáveis).
  - `worker` (mesma conexão e RabbitMQ; depende de `rabbitmq` e `api` saudáveis; `restart: unless-stopped`).
  - `web` (build da Task 3; `${WEB_PORT:-8080}:80`; depende de `api` saudável).
  - Variáveis com padrão `${VAR:-valor}`: `POSTGRES_DB/USER/PASSWORD` (`agenda`), `RABBITMQ_USER/PASSWORD` (`agenda`), `JWT_SECRET`, `WEB_PORT`, `API_PORT`, `RABBITMQ_MANAGEMENT_PORT`.
- [ ] **Step 2:** `.env.example` com as mesmas variáveis, comentadas em pt-BR (inclui como gerar um segredo: `openssl rand -base64 48`).
- [ ] **Step 3: Verificação ponta a ponta**
  - `docker compose up --build -d` → `docker compose ps` com `postgres`, `rabbitmq`, `api` e `web` `healthy` e `worker` `running`.
  - `curl` em `http://localhost:8080/login` e `/rota-inexistente` → 200 com o HTML do SPA (Review Focus 2); `POST /api/auth/login` com senha errada via `:8080` → 401 ProblemDetails JSON (Review Focus 5); `http://localhost:5080/swagger/index.html` → 200.
  - Roteiro Playwright (scratchpad) com `BASE=http://localhost:8080` → 18/18, incluindo o histórico gravado pelo Worker.
  - `docker compose stop api` → no navegador, ação dá "Não foi possível conectar ao servidor." (502 do nginx); `docker compose start api`.
  - `docker compose down -v`.
- [ ] **Step 4: Commit** — `build(docker): compose com Postgres, RabbitMQ, API, Worker e front`

### Task 5: README final

**Files:**
- Create: `README.md`
- Modify: `frontend/README.md` (trocar o texto do scaffold por um ponteiro curto para o README da raiz + comandos do front)

- [ ] **Step 1:** `README.md` (pt-BR) com as seções:
  1. **Visão geral** — o que é, stack, o que atende do enunciado (obrigatórios e diferenciais).
  2. **Como rodar com Docker** — `docker compose up --build`; URLs (app 8080, Swagger 5080, RabbitMQ 15672 com `agenda/agenda`); `.env` opcional; `docker compose down -v`.
  3. **Desenvolvimento local** — pré-requisitos (.NET 10 SDK, Node 24, Docker); subir Postgres (5432) e RabbitMQ (5672/15672) com os dois `docker run` do README (o compose não publica essas portas) e rodar `dotnet run` da API (5080) e do Worker e `npm run dev` (5173, proxy `/api` → 5080).
  4. **Testes** — `dotnet test backend/Agenda.slnx` (precisa de Docker: Testcontainers); `backend/scripts/coverage.sh` (precisa de Docker; meta 80% Domain/Application; números atuais); `npm run test:unit` / `npm run test:coverage` no front (números atuais).
  5. **Arquitetura** — camadas e dependências; fluxo de uma requisição (controller → MediatR → behaviors → handler → repositório/UoW → evento); leitura com Dapper; topologia RabbitMQ (exchange, fila, DLX/DLQ, routing keys) e o Worker de auditoria (idempotência pelo MessageId, ack/nack).
  6. **Regras de negócio** — U1–U4 e C1–C10, copiadas do spec.
  7. **API** — tabela dos endpoints, auth Bearer, formato de erro (ProblemDetails, 409 por versão `xmin`).
  8. **Decisões técnicas e trade-offs** — Mapperly no lugar do AutoMapper; MediatR 12.5.0; handlers como casos de uso (sem `ContactService`); `RabbitMQ.Client` puro; sem outbox (eventos podem se perder entre commit e publicação → evolução); histórico de contato de outro usuário retorna `[]` de propósito; Swagger ligado em todos os ambientes; `PhoneInput` próprio em vez de `InputMask` (10/11 dígitos); mapeamento do 409 de duplicidade para o campo pelo texto da mensagem; sem ForwardedHeaders; hard delete mantendo histórico.
  9. **Segurança** — JWT HS256, hash de senha, isolamento por usuário, segredo por variável, `.env` fora do git.
  10. **Evoluções** — outbox, refresh token, e2e no CI, pendências menores conhecidas.
- [ ] **Step 2: Verificação em máquina "limpa"** — `git clone` do repositório local para o scratchpad e, a partir do clone, seguir o README ao pé da letra: `docker compose up --build -d` → tudo saudável; cadastrar e criar um contato pelo navegador (Playwright); `docker compose down -v`. Conferir que cada comando citado no README existe e roda.
- [ ] **Step 3: Commit** — `docs: README final`
