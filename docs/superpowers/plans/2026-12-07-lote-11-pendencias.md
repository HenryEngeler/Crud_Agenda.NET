# Lote 11 — Pendências menores dos lotes 5–10

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Fechar as pendências menores registradas nas revisões finais dos lotes 5 a 10, sem mudar comportamento visível além do descrito.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md`

## Global Constraints

- TDD onde o comportamento é observável em teste; onde não é (configuração de imagem/nginx), verificação por comando com saída conferida.
- Suítes verdes ao fim de cada task: `dotnet test backend/Agenda.slnx`, `npx vitest run`, Playwright 18/18 na stack Docker ao final.
- Commits com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Sem push.

## Fora do escopo (já resolvido)

- "Excluir contato já excluído retorna 409": já retorna 404 (`SecurityAndConcurrencyTests.Excluir_duas_vezes_retorna_204_e_depois_404`).

## Review Focus

1. Consumer que se reinscreve depois de perder o canal não pode criar consumidor duplicado quando a conexão se recupera sozinha (recovery automático).
2. Publisher que declara a topologia uma vez por conexão precisa voltar a declarar se a publicação falhar (ex.: exchange removido).
3. CSP do nginx não pode quebrar o PrimeVue (estilos injetados em tempo de execução) nem a fonte de ícones.
4. Cabeçalhos de segurança precisam valer em todas as `location` (o `add_header` de uma `location` anula os herdados).
5. Worker na imagem Docker sem `RabbitMq__HostName` precisa falhar com a mensagem clara; `dotnet run` local continua funcionando.

---

### Task 1: Mensageria

- **Consumer reinscreve** quando o broker cancela o consumidor (ex.: fila removida) ou fecha o canal: teste `Fila_removida_o_consumidor_se_reinscreve` (remove a fila pela API de gerenciamento, publica de novo → linha de auditoria gravada). Implementação: o canal perdido é descartado (sem duplicar no recovery) e o laço de reconexão recria canal, topologia e consumidor.
- **Publisher declara a topologia uma vez por conexão** e redeclara após falha: teste `Exchange_removido_e_redeclarado_na_proxima_publicacao` (remove o exchange; 1ª publicação falha e é logada, a seguinte chega à fila).
- O canal por publicação continua (decisão: canal com confirmação compartilhado entre requisições concorrentes exigiria serialização; custo de abrir canal é 1 ida e volta).

### Task 2: Persistência e testes do backend

- `NpgsqlDataSource` registrado por fábrica (o container descarta) e compartilhado com o EF (`UseNpgsql(dataSource)`): teste `DataSource_e_descartado_com_o_container`.
- `UnitOfWork`: a consulta pós-conflito usa `CancellationToken.None` (requisição cancelada no meio não vira 500). Sem teste determinístico possível — ruling.
- Constantes de emissor/audiência do JWT dos testes de integração num lugar só (`TestJwt`).

### Task 3: Worker e imagens Docker

- `RabbitMq` do Worker sai do `appsettings.json` e vai para `appsettings.Development.json` (o `launchSettings` já usa Development): na imagem, sem a variável, o guard dispara.
- `appsettings.Development.json` não é publicado (API e Worker): `CopyToPublishDirectory="Never"`.
- Dockerfiles copiam só os projetos de que cada imagem precisa.
- `frontend/.dockerignore` exclui `.env*.local`.
- nginx: `server_tokens off`; cabeçalhos `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` e CSP em todas as respostas (snippet incluído em cada `location`); `Cache-Control` único em `/assets/`.
- Verificação: imagens compilam; `docker run` do Worker sem variável → mensagem clara; `ls` na imagem sem `appsettings.Development.json`; `curl -I` mostra os cabeçalhos em `/`, `/assets/...` e `/api/...`; Playwright 18/18 sem violações de CSP no console.

### Task 4: Testes do front

- `ContactToolbar`: limpar a busca (`'ana'` → `''`) emite `''`.
- `ContactsPage.spec`: seleciona o diálogo de confirmação por `[role="alertdialog"]`, não pela classe do PrimeVue.
- `ContactHistoryDrawer`: o teste de 401 confirma que o painel renderizou e que não há mensagem de erro.
