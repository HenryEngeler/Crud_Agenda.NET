# Lote 9 — Front: testes de componentes, cobertura e acabamentos — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Cobrir os componentes do front com testes (Vitest + @vue/test-utils), gerar relatório de cobertura do front com meta, e fechar as melhorias pequenas adiadas nos lotes 7 e 8 — cada uma com o teste que a prova.

**Architecture:** Um helper de montagem (`src/test/mount.ts`) instala PrimeVue, ToastService, ConfirmationService, Tooltip, Pinia de teste e um router em memória, para os componentes serem testados como são usados. A API é sempre mockada (`vi.mock('@/api/...')`). Correções entram como RED → GREEN dentro do teste do componente afetado.

**Tech Stack:** Vitest 4.1.12, @vue/test-utils 2.6, jsdom, **@vitest/coverage-v8 4.1.12**.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seção 6.8 — "Testes (Vitest + @vue/test-utils): validação Zod/telefone, ContactFormDialog (erros e submit), ContactTable (renderização/eventos), store de auth e interceptor")

## Global Constraints

- Já cobertos (lotes 7–8): validação Zod/telefone, store de auth, interceptor, guard, `useContacts`, `PhoneInput`. Este lote cobre os componentes restantes.
- Testes por comportamento visível (texto, atributos ARIA, eventos emitidos, chamadas à API), não por detalhes internos do PrimeVue.
- Cobertura: `npm run test:coverage` → relatório em `frontend/coverage/` (HTML + texto), **meta global ≥ 80% de linhas e de funções** (thresholds no `vitest.config.ts`, falha abaixo disso). Excluídos: `src/main.ts`, `src/locale/**`, `src/test/**`, `**/__tests__/**`, `*.d.ts`.
- Melhorias adiadas a fechar (cada uma com teste):
  1. `Password` recebe `autocomplete` via `input-props` (login `current-password`, cadastro `new-password`).
  2. Mensagens de erro ligadas por `aria-describedby` em todos os campos de login/cadastro (no `Password` via `input-props`).
  3. Erro de rede/5xx nos formulários aparece **só** no toast (não também inline).
  4. Senha só com espaços no cadastro → `"A senha é obrigatória."`.
  5. Botão Editar desabilitado enquanto a linha está ocupada.
  6. "Recarregar" (409 de versão) mantém o diálogo aberto: busca o contato atual (`contactsApi.get`), preenche o formulário com os dados novos e mostra `"Os dados foram recarregados. Revise e salve novamente."`; o `save` passa a receber o contato atual (`save(input, contact)`).
  7. Busca só emite quando o termo sem espaços nas pontas muda.
  8. `FavoriteToggle`: rótulo fixo `Favorito: {nome}` com `aria-pressed`; tooltip continua variável; coluna com cabeçalho acessível "Favorito" (visualmente oculto).
  9. Lista vazia numa página > 1 (ex.: outra aba excluiu tudo) → volta para a última página válida (ou 1) e recarrega uma vez.
- Mantido (ruling): o 409 de duplicidade é ligado ao campo pelo texto da mensagem do backend — documentado no README (lote 10).
- `type-check`, `lint`, `build` limpos.

## Review Focus

1. Testes que passam sem exercitar nada (ex.: asserção sobre mock que o próprio teste chamou, `await` faltando antes do `expect`, componente PrimeVue não renderizado no jsdom).
2. Teste acoplado a classes internas do PrimeVue que quebraria numa atualização de patch.
3. "Recarregar" com o contato já excluído (404 no `get`) → toast "Este contato não existe mais.", diálogo fecha, lista recarrega.
4. Thresholds de cobertura inflados por exclusões amplas demais.
5. Testes que dependem de timers reais (lentos/instáveis) em vez de fake timers.

---

### Task 1: Infra de testes de componente + cobertura

**Files:** Create: `src/test/mount.ts`. Modify: `vitest.config.ts`, `package.json` (script `test:coverage`, devDependency `@vitest/coverage-v8@4.1.12` exata). Test: `src/components/contacts/__tests__/FavoriteToggle.spec.ts`.

**Interfaces:**
- Produces: `mountWithPlugins<C>(component: C, options?: MountingOptions & { route?: string; pinia?: Pinia }): Promise<{ wrapper; router; toastSpy }>` — instala `PrimeVue` (`unstyled: false`, locale pt-BR), `ToastService`, `ConfirmationService`, diretiva `tooltip`, uma Pinia ativa (`createPinia`) e um router `createMemoryHistory` com as rotas `login`, `register`, `contacts` (componentes vazios), navega para `route` (padrão `/`) e espiona `toast.add` (via `useToast` real + `vi.spyOn` no serviço global). `attachTo: document.body` para teleports (Dialog/Drawer/ConfirmDialog/Toast).
- `vitest.config.ts`: `coverage: { provider: 'v8', reporter: ['text', 'html'], reportsDirectory: 'coverage', include: ['src/**/*.{ts,vue}'], exclude: [...], thresholds: { lines: 80, functions: 80 } }`.

- [ ] **Step 1: Teste que falha** — `FavoriteToggle.spec`: `aria-pressed` reflete `active`; rótulo `Favorito: Ana Souza` (prop `name`) igual nos dois estados (item 8 — falha hoje); clique emite `toggle`; `loading` desabilita.
- [ ] **Step 2: Rodar e ver falhar.** **Step 3: Implementar** helper, config e item 8 (inclui cabeçalho oculto na `ContactTable`). **Step 4: Rodar** → PASS; `npm run test:coverage` gera o relatório (meta ainda pode falhar — registrar o número).
- [ ] **Step 5: Commit** — `test(front): infraestrutura de testes de componente e cobertura`

---

### Task 2: Formulários de autenticação e páginas

**Files:** Modify: `LoginForm.vue`, `RegisterForm.vue`, `validation/rules.ts`. Tests: `src/components/auth/__tests__/LoginForm.spec.ts`, `RegisterForm.spec.ts`, `src/pages/__tests__/LoginPage.spec.ts`, `src/components/layout/__tests__/AppHeader.spec.ts`; `validation/__tests__/auth.spec.ts` (caso novo).

- [ ] **Step 1: Testes que falham** (`vi.mock('@/api/auth')`):
  - LoginForm: submit vazio mostra as duas mensagens e não chama a API; credenciais válidas → `authApi.login` com e-mail normalizado e emite `success`; 401 → `"E-mail ou senha inválidos."` inline, sem toast; erro de rede (status 0) → toast e **sem** mensagem inline (item 3); input de senha tem `autocomplete="current-password"` (item 1); campo com erro tem `aria-describedby` apontando para o texto do erro, inclusive senha (item 2).
  - RegisterForm: senhas diferentes → erro em confirmação; 409 → erro no campo e-mail; senha `"        "` → `"A senha é obrigatória."` (item 4, também em `auth.spec`); `autocomplete="new-password"` nos dois campos de senha; `aria-describedby` em nome/e-mail/senha/confirmação.
  - LoginPage: `?expired=1` mostra "Sua sessão expirou. Entre novamente."; `success` navega para `safeRedirect(redirect)` (`/?page=2` mantém; `//evil.com` → `/`).
  - AppHeader: mostra nome e iniciais; "Sair" desloga, toast "Sessão encerrada." e vai para `login`; botão de tema alterna `app-dark` e o `aria-label`.
- [ ] **Step 2: Rodar e ver falhar** (itens 1–4). **Step 3: Implementar.** **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `test(front): formulários de autenticação, login e cabeçalho`

---

### Task 3: Componentes de contatos

**Files:** Modify: `ContactTable.vue`, `ContactToolbar.vue`, `ContactFormDialog.vue`, `ContactsPage.vue`, `composables/useContacts.ts`. Tests: `src/components/contacts/__tests__/{ContactTable,ContactToolbar,ContactFormDialog,ContactHistoryDrawer}.spec.ts`, `src/pages/__tests__/ContactsPage.spec.ts`; `useContacts.spec.ts` (caso novo).

**Interfaces:**
- Changes: `ContactFormDialog` prop `save: (input: ContactInput, contact: Contact | null) => Promise<unknown>`; `ContactsPage.save(input, contact)` usa o `contact` recebido.

- [ ] **Step 1: Testes que falham** (`vi.mock('@/api/contacts')`):
  - ContactTable: renderiza nome, e-mail e `phoneFormatted`; estado vazio "Nenhum contato encontrado."; botões emitem `edit`/`history`/`delete`/`toggle-favorite` com o contato; trocar página emite `page(2, 10)`; clicar no cabeçalho "E-mail" emite `sort('email', false)`; linha ocupada desabilita Excluir **e Editar** (item 5).
  - ContactToolbar (fake timers): digitar emite `update:search` após 300 ms (não antes); `"ana"` → `"ana "` não emite de novo (item 7); "Novo contato" emite `create`.
  - ContactFormDialog: abre vazio ("Novo contato") ou preenchido ("Editar contato", sem o switch de favorito); submit inválido mostra erros sem chamar `save`; válido chama `save(input normalizado, contato)` e fecha; 409 "…e-mail." → erro no e-mail; 409 "…telefone." → erro no telefone; 409 de versão → mensagem + "Recarregar"; "Recarregar" chama `contactsApi.get`, preenche com os dados novos, mantém aberto, mostra o aviso e emite `reload` (item 6); `get` com 404 → toast, fecha, `reload`; `save` com 404 → toast, fecha, `reload`; status 0 → só toast.
  - ContactHistoryDrawer: ao abrir chama `contactsApi.history(id)` e mostra os rótulos (mais recente primeiro); vazio mostra a explicação do Worker; erro 500 mostra a mensagem; 401 não mostra erro.
  - ContactsPage (integração com API mockada): carrega e mostra o total ("2 contatos"); criar pelo diálogo chama `contactsApi.create` e mostra "Contato criado."; excluir pede confirmação e só chama `remove` ao aceitar; favoritar com 404 → toast "Este contato não existe mais." e recarrega.
  - useContacts: lista vazia na página 3 com `totalCount` 12 → recarrega na página 2; com `totalCount` 0 → página 1 (item 9).
- [ ] **Step 2: Rodar e ver falhar** (itens 5, 6, 7, 9). **Step 3: Implementar.** **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `test(front): componentes e página de contatos`

---

### Task 4: Meta de cobertura e verificação final

- [ ] **Step 1:** `npm run test:coverage` → passa com ≥ 80% de linhas e funções. Se faltar, cobrir o que estiver descoberto com testes de comportamento (sem ampliar exclusões).
- [ ] **Step 2:** `type-check`, `lint`, `build` limpos; rodar o roteiro Playwright do lote 8 (scratchpad) contra a stack real → 18/18.
- [ ] **Step 3: Commit** — `test(front): meta de cobertura`
