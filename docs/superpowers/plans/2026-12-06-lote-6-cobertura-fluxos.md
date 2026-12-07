# Lote 6 — Cobertura e fluxos extras — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Gerar o relatório de cobertura do backend com um comando (com meta verificada) e cobrir os fluxos que ainda não têm teste automatizado: tokens adulterados/expirados, edição concorrente, contato excluído por outra operação e o caminho completo API → RabbitMQ → Worker → histórico.

**Architecture:** Cobertura com coverlet (já referenciado nos projetos de teste) + ReportGenerator como ferramenta local, configurados num `coverage.runsettings` que exclui código gerado e migrations; um script roda tudo e falha se Domain ou Application ficarem abaixo de 80%. Os fluxos novos são testes de integração; o único código de produção alterado é o `UnitOfWork` (contato que sumiu durante a operação → 404 em vez de 409).

**Tech Stack:** coverlet.collector 6.0.4 (existente), dotnet-reportgenerator-globaltool 5.6.3, Testcontainers.RabbitMq 4.17.0 (já usado na Infrastructure.Tests).

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 — C1, C7, C10 — e 6.7)

## Global Constraints

- Meta de cobertura (spec 6.7): **≥ 80% de linhas em Domain e em Application**, cada um.
- Relatório em `backend/coverage/` (já no `.gitignore`): HTML + `Summary.txt`.
- Excluídos da medição: código com `[GeneratedCode]`/`[ExcludeFromCodeCoverage]` (regex geradas, Mapperly) e `**/Migrations/*.cs`. `DesignTimeDbContextFactory` recebe `[ExcludeFromCodeCoverage]` (só é usado pelo `dotnet ef`).
- Contato excluído por outra operação durante update/delete/favoritar → **404** `NotFoundException("Contato", id)`; versão diferente com o contato ainda existente → **409** (mensagem atual mantida).
- Herda as Global Constraints dos lotes 1–5.

## Review Focus

1. Duas abas editam o mesmo contato ao mesmo tempo → exatamente uma vence, a outra recebe 409 (nunca 500, nunca as duas 200).
2. Uma aba exclui enquanto a outra edita/exclui → a segunda recebe 404, não 409 nem 500.
3. Token expirado, assinado com outra chave ou de outro emissor/público → 401 ProblemDetails, nunca 500.
4. Evento publicado pela API real chega ao histórico pelo Worker real (sem fake), na ordem das ações.
5. Script de cobertura falha (exit ≠ 0) quando um teste falha ou a meta não é atingida.

---

### Task 1: Relatório de cobertura com meta

**Files:** Create: `backend/coverage.runsettings`, `backend/scripts/coverage.sh`. Modify: `backend/dotnet-tools.json` (reportgenerator), `src/Agenda.Infrastructure/Persistence/DesignTimeDbContextFactory.cs` (`[ExcludeFromCodeCoverage]`).

**Interfaces:**
- Produces: `./scripts/coverage.sh` (rodado em `backend/`): `dotnet tool restore` → limpa `coverage/` → `dotnet test Agenda.slnx --settings coverage.runsettings --collect "XPlat Code Coverage" --results-directory coverage/raw` → `dotnet reportgenerator` (`Html;TextSummary`, `-assemblyfilters:+Agenda.*`) → imprime o resumo → verifica a meta por assembly lendo `coverage/report/Summary.txt`; sai com código ≠ 0 se os testes falharem ou se Domain/Application < 80%. `set -euo pipefail`.
- `coverage.runsettings`: `DataCollector "XPlat code coverage"` com `Format=cobertura`, `ExcludeByAttribute=GeneratedCodeAttribute,CompilerGeneratedAttribute,ExcludeFromCodeCoverageAttribute`, `ExcludeByFile=**/Migrations/*.cs`, `Exclude=[*.Tests]*,[*.IntegrationTests]*`.

- [ ] **Step 1:** Instalar a ferramenta local (`dotnet tool install dotnet-reportgenerator-globaltool --version 5.6.3`), criar `coverage.runsettings`, o script (`chmod +x`) e o atributo no `DesignTimeDbContextFactory`.
- [ ] **Step 2: Verificar** — `./scripts/coverage.sh` → exit 0; `Summary.txt` sem classes `System.Text.RegularExpressions.Generated` nem `DesignTimeDbContextFactory`; Domain e Application ≥ 80%; `coverage/report/index.html` existe.
- [ ] **Step 3: Verificar a meta (negativo)** — rodar o script com `COVERAGE_MIN=101` (variável que sobrescreve o 80) → exit ≠ 0 com mensagem `Cobertura de Agenda.Domain abaixo de 101%`.
- [ ] **Step 4: Commit** — `build: relatório de cobertura com meta mínima`

---

### Task 2: Contato que sumiu durante a operação → 404

**Files:** Modify: `src/Agenda.Infrastructure/Persistence/UnitOfWork.cs`. Test: `tests/Agenda.Infrastructure.Tests/Persistence/UnitOfWorkTests.cs` (existente).

**Interfaces:**
- Produces: no `catch (DbUpdateConcurrencyException ex)`: para a entrada `Contact` em conflito, `await entry.GetDatabaseValuesAsync(ct)`; se `null` → `NotFoundException("Contato", contact.Id)`; senão o `ConflictException` atual.

- [ ] **Step 1: Testes que falham** (dois `AgendaDbContext` carregam o mesmo contato; o primeiro exclui e salva)
  - `Excluir_contato_ja_excluido_por_outra_operacao_lanca_NotFound` — o segundo `Remove` + `SaveChangesAsync` → `NotFoundException`.
  - `Atualizar_contato_excluido_por_outra_operacao_lanca_NotFound` — o segundo `Update(...)` + `SaveChangesAsync` → `NotFoundException`.
  - O teste existente de versão antiga continua lançando `ConflictException`.
- [ ] **Step 2: Rodar e ver falhar** (hoje: `ConflictException`).
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `fix(persistence): contato excluído por outra operação retorna 404`

---

### Task 3: Fluxos de sessão e concorrência pela API

**Files:** Create: `tests/Agenda.Api.IntegrationTests/SecurityAndConcurrencyTests.cs`. Modify: `HttpHelpers.cs` (helper de token).

**Interfaces:**
- Consumes: `ApiFactory` (`JwtSecret`, issuer `agenda-api`, audience `agenda-web`), `HttpHelpers.AuthenticatedClientAsync`.
- Produces: `static string HttpHelpers.CreateToken(Guid userId, string secret = ApiFactory.JwtSecret, string issuer = "agenda-api", string audience = "agenda-web", DateTime? expires = null)` usando `JsonWebTokenHandler` (HMAC-SHA256, claims `sub`/`email`/`name`; `NotBefore`/`IssuedAt` antes de `expires`).

- [ ] **Step 1: Testes que falham/novos**
  - Theory `Token_adulterado_retorna_401_problem` (`GET /api/contacts`) — casos: expirado há 5 min (`expires = UtcNow - 5min`, além do ClockSkew de 30 s), outra chave, outro emissor, outro público → 401, `content-type` `application/problem+json`, `title == "Não autenticado."`.
  - `Token_valido_gerado_no_teste_e_aceito` (controle: mesmo helper com valores corretos e `sub` de um usuário registrado → 200), garantindo que a theory falha pelo motivo certo.
  - `Edicoes_simultaneas_com_a_mesma_versao_uma_vence_e_outra_recebe_409` — cria contato; dispara 2 `PUT` em paralelo (`Task.WhenAll`) com a mesma `version` e nomes diferentes → status ordenados `[200, 409]`; `GET` final tem o nome do vencedor.
  - `Excluir_duas_vezes_retorna_204_e_depois_404`.
  - `Favoritar_contato_excluido_retorna_404`.
- [ ] **Step 2: Rodar** — os testes de token devem passar já (a validação existe — são cobertura nova); se algum falhar, é bug: corrigir com systematic-debugging.
- [ ] **Step 3: Commit** — `test(api): tokens adulterados, edição concorrente e exclusão repetida`

---

### Task 4: Pipeline completo API → RabbitMQ → Worker → histórico

**Files:** Create: `tests/Agenda.Api.IntegrationTests/Pipeline/PipelineFactory.cs`, `Pipeline/AuditPipelineTests.cs`. Modify: `Agenda.Api.IntegrationTests.csproj` (+ `Testcontainers.RabbitMq` 4.17.0).

**Interfaces:**
- Produces: `PipelineFactory : WebApplicationFactory<Program>, IAsyncLifetime` (collection `"pipeline"`) — sobe `postgres:17-alpine` + `rabbitmq:4-management-alpine` (usuário `agenda`); `UseSetting` para `ConnectionStrings:Postgres`, `Jwt:*`, `RabbitMq:HostName/Port/UserName/Password`; em `ConfigureTestServices` adiciona `services.AddHostedService<AuditConsumerService>()` (o publisher real vem do `AddMessaging`, nenhum fake).

- [ ] **Step 1: Teste**
  - `Acoes_na_api_aparecem_no_historico_via_worker` — registra, cria, edita (com `version`), favorita e exclui um contato; `WaitUntil` (10 s) até `GET /api/contacts/{id}/history` ter 4 itens; ações (ordenadas por `occurredAt`) == `["Created", "Updated", "FavoriteToggled", "Deleted"]`; o payload do `Updated` contém o nome novo.
- [ ] **Step 2: Rodar** → PASS (substitui a verificação manual do lote 5 por um teste automatizado). Rodar 2× para checar estabilidade.
- [ ] **Step 3: Suíte inteira + cobertura** — `./scripts/coverage.sh` → exit 0, 0 warnings.
- [ ] **Step 4: Commit** — `test(api): pipeline completo de auditoria com RabbitMQ e Worker reais`
