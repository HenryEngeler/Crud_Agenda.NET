# Lote 7 — Front: scaffold, PrimeVue, rotas e autenticação — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Criar o front em `frontend/` (Vue 3 + Vite + TS + PrimeVue 4 Aura) com cliente HTTP, store de autenticação, rotas protegidas, telas de login e cadastro integradas à API e o layout autenticado (cabeçalho com usuário e sair) — a página de contatos fica como casca para o lote 8.

**Architecture:** Camadas finas: `api/` (Axios + tradução de ProblemDetails), `stores/` (Pinia), `validation/` (Zod espelhando as regras do backend), `components/` (formulários e layout) e `pages/` (composição). Em dev, o Vite faz proxy de `/api` para `http://localhost:5080`; no Docker (lote 10), o nginx faz o mesmo — o front sempre chama `/api` relativo.

**Tech Stack:** scaffold `create-vue@3.24.0` (Vue 3.5, Vite 8, TypeScript 6, Pinia 4, Vue Router 5, Vitest 4, ESLint + oxlint + Prettier, versões escolhidas pelo template); **PrimeVue 4.5.5** + `@primeuix/themes` 1.2.5 (Aura) + `primeicons` 7.0.0; Axios 1.22.0; Zod 4.6.7.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 — U1–U4 — e 6.8)

## Global Constraints

- PrimeVue **4** (spec 6.8), não a 5.0 (lançada há 9 dias). Tema Aura, `darkModeSelector: '.app-dark'`, locale pt-BR nos textos dos componentes usados.
- Toda a interface em pt-BR. Mensagens de validação idênticas às do backend quando houver equivalente.
- Regras espelhadas (Zod): nome 3–100 caracteres, só letras/espaço/apóstrofo/hífen, começando por letra; e-mail válido, máx. 150; senha ≥ 8 com maiúscula, minúscula e dígito.
- API: erros são ProblemDetails (`title`, `detail`, `status`) e, em 400, `errors: { campoCamelCase: string[] }`. `POST /api/auth/register` → 201 e `POST /api/auth/login` → 200, ambos com `{ accessToken, expiresAt, user: { id, name, email } }`. Login inválido → 401 com `detail = "E-mail ou senha inválidos."`; e-mail já cadastrado → 409 com `detail = "Já existe uma conta com este e-mail."`.
- Sessão em `localStorage` (chave `agenda.auth`); expirada = deslogada. Interceptor: injeta `Authorization: Bearer`; em 401 de rota que **não** seja `/auth/*` → logout e vai para `/login?redirect=<rota atual>`.
- Testes de lógica (validação, tradução de erros, store, interceptor, guard) entram neste lote com TDD; testes de componentes ficam no lote 9.
- `npm run type-check`, `npm run lint` e `npm run build` sem erros; commits pequenos.

## Review Focus

1. Token expira com a aba aberta → próxima chamada dá 401 → usuário volta ao login com `redirect`, sem loop e sem toast duplicado.
2. Login com senha errada → mensagem "E-mail ou senha inválidos." no formulário, sem deslogar nem redirecionar (401 de `/auth/*` é ignorado pelo interceptor).
3. Usuário logado abre `/login` → vai para `/`; deslogado abre `/` → vai para `/login?redirect=/`; `redirect` externo (`//evil.com`, `https://…`) é ignorado.
4. API fora do ar / erro de rede → toast "Não foi possível conectar ao servidor." em vez de exceção sem tratamento.
5. `localStorage` com JSON corrompido ou formato antigo → app abre deslogado, sem quebrar.

---

## Estrutura de arquivos

```
frontend/
├── index.html  package.json  vite.config.ts  vitest.config.ts  tsconfig*.json  eslint.config.ts  .env.example
└── src/
    ├── main.ts                       # Pinia, Router, PrimeVue (Aura + pt-BR), ToastService, ConfirmationService
    ├── App.vue                       # <Toast/> + <RouterView/>
    ├── assets/main.css
    ├── api/
    │   ├── http.ts                   # instância Axios + interceptors (createHttp para teste)
    │   ├── errors.ts                 # ApiError + toApiError
    │   └── auth.ts                   # login/register + tipos
    ├── stores/auth.ts
    ├── validation/{rules.ts,auth.ts}
    ├── router/index.ts               # rotas + guard (safeRedirect)
    ├── composables/useFormErrors.ts  # junta erros do Zod e da API por campo
    ├── components/
    │   ├── layout/{AppLayout.vue,AppHeader.vue}
    │   └── auth/{LoginForm.vue,RegisterForm.vue,AuthCard.vue}
    └── pages/{LoginPage.vue,RegisterPage.vue,ContactsPage.vue,NotFoundPage.vue}
```

---

### Task 1: Scaffold + PrimeVue

**Files:** Create: `frontend/` via `npx create-vue@3.24.0 frontend --ts --router --pinia --vitest --eslint --prettier`; remover o conteúdo de demonstração (`HelloWorld`, `TheWelcome`, `views/`, `stores/counter`, ícones, testes de exemplo). Modify: `main.ts`, `App.vue`, `vite.config.ts`, `assets/main.css`; Create: `.env.example`.

**Interfaces:**
- Produces: `vite.config.ts` com `server: { port: 5173, proxy: { '/api': { target: process.env.VITE_API_PROXY ?? 'http://localhost:5080', changeOrigin: true } } }`; `main.ts` registra `PrimeVue` (`theme: { preset: Aura, options: { darkModeSelector: '.app-dark' } }`, `locale` pt-BR com as chaves usadas: `accept`, `reject`, `choose`, `cancel`, `emptyMessage`, `emptySearchMessage`, `weak`, `medium`, `strong`, `passwordPrompt`), `ToastService`, `ConfirmationService`, Pinia e Router.

- [ ] **Step 1:** Scaffold, instalar `primevue@4.5.5 @primeuix/themes@1.2.5 primeicons@7.0.0 axios@1.22.0 zod@4.6.7` (versões exatas), limpar demo, configurar `main.ts`/`App.vue`/proxy.
- [ ] **Step 2: Verificar** — `npm run type-check && npm run lint && npm run build` sem erros; `npx vitest run` com 0 testes não falha (`passWithNoTests`).
- [ ] **Step 3: Commit** — `feat(front): scaffold Vue 3 + PrimeVue 4 (Aura)`

---

### Task 2: Validação (Zod) e tradução de erros da API

**Files:** Create: `src/validation/rules.ts`, `src/validation/auth.ts`, `src/api/errors.ts`. Tests: `src/validation/__tests__/auth.spec.ts`, `src/api/__tests__/errors.spec.ts`.

**Interfaces:**
- Produces:
  - `rules.ts`: `nameRule`, `emailRule`, `passwordRule` (Zod), com mensagens: `"O nome deve ter entre 3 e 100 caracteres."`, `"O nome deve conter apenas letras, espaços, apóstrofos e hífens."`, `"Informe um e-mail válido."`, `"O e-mail deve ter no máximo 150 caracteres."`, `"A senha deve ter pelo menos 8 caracteres."`, `"A senha deve conter letras maiúsculas, minúsculas e números."`, campo vazio → `"Campo obrigatório."`.
  - `auth.ts`: `loginSchema` (email, password obrigatórios — sem regras de força no login), `registerSchema` (name, email, password, `confirmPassword` igual → `"As senhas não conferem."`); tipos `LoginInput`, `RegisterInput`; `fieldErrors(result): Record<string, string>` (primeira mensagem por campo).
  - `errors.ts`: `class ApiError extends Error { status: number; title: string; fieldErrors: Record<string, string> }`; `toApiError(error: unknown): ApiError` — resposta ProblemDetails → `message = detail ?? title`, `fieldErrors` com a primeira mensagem de cada chave; sem resposta (rede) → `status 0`, `"Não foi possível conectar ao servidor."`; resposta não-ProblemDetails → `"Erro inesperado (HTTP <status>)."`.

- [ ] **Step 1: Testes que falham**
  - `auth.spec.ts`: register válido passa; nome `"Jo"`, `"Ana3"`, `"'Ana"` falham com a mensagem certa; `"Ana D'Ávila-Souza"` passa; e-mail de 151 caracteres falha; senha `"senha123"` e `"SENHA123"` e `"Senhaabc"` falham, `"Senha123"` passa; `confirmPassword` diferente → erro em `confirmPassword`; login com campos vazios → `"Campo obrigatório."` em ambos; login aceita senha fraca.
  - `errors.spec.ts`: 400 com `errors: { name: ["a","b"], email: ["c"] }` → `fieldErrors {name:"a", email:"c"}`, `status 400`; 401 com `detail` → `message` = detail; 409 sem `errors` → `fieldErrors {}`; erro de rede (AxiosError sem `response`) → status 0 e mensagem de conexão; 500 com corpo HTML → `"Erro inesperado (HTTP 500)."`; valor que não é AxiosError (ex.: `new Error("x")`) → status 0, message `"x"`.
- [ ] **Step 2: Rodar e ver falhar** — `npx vitest run`.
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(front): validação com Zod e tradução de ProblemDetails`

---

### Task 3: Store de autenticação, cliente HTTP e guard de rotas

**Files:** Create: `src/stores/auth.ts`, `src/api/http.ts`, `src/api/auth.ts`, `src/router/index.ts`. Tests: `src/stores/__tests__/auth.spec.ts`, `src/api/__tests__/http.spec.ts`, `src/router/__tests__/guard.spec.ts`.

**Interfaces:**
- Consumes: `toApiError`, `ApiError` (Task 2).
- Produces:
  - `api/auth.ts`: tipos `User { id: string; name: string; email: string }`, `AuthResponse { accessToken: string; expiresAt: string; user: User }`; `authApi.login(input: LoginInput)`, `authApi.register(input: Omit<RegisterInput,'confirmPassword'>)` → `Promise<AuthResponse>`.
  - `stores/auth.ts` (`useAuthStore`, setup store): estado `session: AuthResponse | null` carregado de `localStorage['agenda.auth']` (JSON inválido/formato inesperado/expirado → `null` e remove a chave); `user`, `token`, `isAuthenticated` (token e `Date.now() < expiresAt`); `login(input)`, `register(input)` (chamam a API, salvam a sessão), `logout()` (limpa estado e storage).
  - `api/http.ts`: `createHttp(options: { getToken: () => string | null; onUnauthorized: () => void }): AxiosInstance` (`baseURL: '/api'`, timeout 15 s; request injeta Bearer; response: erro → se `status === 401` e a URL não começa com `/auth/` → `onUnauthorized()`; sempre rejeita com `toApiError(error)`). `http` default criado com o store e o router (`onUnauthorized`: `logout()` + `router.push({ name: 'login', query: { redirect: currentRoute.fullPath } })`, só se ainda não estiver no login).
  - `router/index.ts`: rotas `/login` (name `login`, `meta.guestOnly`), `/register` (`register`, `guestOnly`), `/` (`contacts`, `meta.requiresAuth`, dentro de `AppLayout`), `/:pathMatch(.*)*` → `NotFoundPage`; `export function authGuard(to, auth)` (pura, testável): `requiresAuth` sem sessão → `{ name: 'login', query: { redirect: to.fullPath } }`; `guestOnly` com sessão → `{ name: 'contacts' }`; senão `true`. `export function safeRedirect(value: unknown): string` → só aceita string começando com `/` e não com `//`; senão `'/'`.
- [ ] **Step 1: Testes que falham** (testes do `http` usam um `adapter` customizado do Axios para simular respostas — sem biblioteca extra)
  - store: sem storage → deslogado; storage válido e não expirado → logado com `user`; expirado → deslogado e chave removida; JSON corrompido → deslogado e chave removida; objeto sem `accessToken` → deslogado; `login` (API mockada com `vi.mock('@/api/auth')`) salva no storage; `logout` limpa.
  - http: injeta `Authorization: Bearer abc` quando há token e não injeta quando não há; 401 em `/contacts` chama `onUnauthorized` uma vez e rejeita com `ApiError` status 401; 401 em `/auth/login` **não** chama `onUnauthorized`; 400 rejeita com `fieldErrors`.
  - guard: as três regras de `authGuard`; `safeRedirect('/contacts?page=2')` → igual; `'//evil.com'`, `'https://evil.com'`, `undefined`, `['/a']` → `'/'`.
- [ ] **Step 2: Rodar e ver falhar.**
- [ ] **Step 3: Implementar.**
- [ ] **Step 4: Rodar** → PASS; `type-check` e `lint` limpos.
- [ ] **Step 5: Commit** — `feat(front): sessão, cliente HTTP com interceptors e guard de rotas`

---

### Task 4: Telas de login/cadastro e layout autenticado

**Files:** Create: `src/composables/useFormErrors.ts`, `components/auth/{AuthCard,LoginForm,RegisterForm}.vue`, `components/layout/{AppLayout,AppHeader}.vue`, `pages/{LoginPage,RegisterPage,ContactsPage,NotFoundPage}.vue`.

**Interfaces:**
- Consumes: `loginSchema`, `registerSchema`, `fieldErrors` (Task 2); `useAuthStore`, `safeRedirect`, `ApiError` (Task 3).
- Produces:
  - `useFormErrors()` → `{ errors: Ref<Record<string,string>>, formError: Ref<string|null>, validate<T>(schema, values): T | null, applyApiError(e: unknown, fieldForConflict?: string) }` — `applyApiError`: `fieldErrors` não vazios → `errors`; 409 com `fieldForConflict` → `errors[field] = message`; senão `formError = message`.
  - `LoginForm`/`RegisterForm`: PrimeVue `InputText`, `Password` (`toggleMask`, `feedback` só no cadastro), `Button` com `loading`, `Message` (severity error) para `formError`, `<small>` com erro por campo e `aria-invalid`; emitem `success` após `auth.login/register`. Erro de e-mail duplicado no cadastro aparece no campo `email`.
  - `LoginPage`/`RegisterPage`: `AuthCard` centralizado com título, formulário e link para a outra tela; no `success` → toast "Bem-vindo(a), <nome>!" e `router.replace(safeRedirect(route.query.redirect))`.
  - `AppLayout`: `AppHeader` + `<RouterView/>`; `AppHeader`: título "Agenda de Contatos", nome do usuário, botão "Sair" (`logout` + toast "Sessão encerrada." + `/login`) e alternância de tema claro/escuro (classe `app-dark` no `<html>`, salva em `localStorage['agenda.theme']`).
  - `ContactsPage`: casca com título "Meus contatos" e texto "Em construção (lote 8)." — substituída no lote 8.
  - `App.vue`: `<Toast position="top-right" />`; toasts de erro de rede vindos de `ApiError.status === 0` disparados pelos formulários.

- [ ] **Step 1: Implementar** os componentes e páginas.
- [ ] **Step 2: Verificar estático** — `npm run type-check && npm run lint && npm run build && npx vitest run` sem erros.
- [ ] **Step 3: Verificar na prática** (Postgres em container + API em `:5080` + `npm run dev`):
  - via proxy do Vite: `curl -X POST localhost:5173/api/auth/register` → 201 (prova o proxy);
  - no navegador (se disponível; senão, registrar no ledger que só o proxy foi verificado): cadastrar → cai em `/` com o nome no cabeçalho; sair → `/login`; login com senha errada → mensagem no formulário; e-mail duplicado no cadastro → erro no campo; abrir `/` deslogado → `/login?redirect=/`; tema escuro alterna e persiste.
- [ ] **Step 4: Commit** — `feat(front): telas de login e cadastro e layout autenticado`
