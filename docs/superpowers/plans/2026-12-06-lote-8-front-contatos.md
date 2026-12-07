# Lote 8 — Front: contatos e histórico — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Substituir a casca de `ContactsPage` pela tela completa de contatos: tabela paginada no servidor com busca, ordenação e favoritos primeiro; diálogo de criar/editar com telefone formatado; favoritar; excluir com confirmação; e painel lateral com o histórico de auditoria.

**Architecture:** `api/contacts.ts` (chamadas tipadas) → `composables/useContacts.ts` (estado da listagem e ações, sem PrimeVue) → componentes de apresentação em `components/contacts/` que recebem props e emitem eventos → `ContactsPage` compõe tudo. Regras de telefone ficam em `lib/phone.ts` e `validation/contact.ts`, espelhando `PhoneNumber` do backend.

**Tech Stack:** o do lote 7 (Vue 3.5, PrimeVue 4.5.5, Zod 4, Axios, Vitest). Componentes PrimeVue: DataTable/Column, Dialog, Drawer, Timeline, IconField/InputIcon, ToggleSwitch, Tag, ConfirmDialog.

**Spec:** `docs/superpowers/specs/2026-12-06-agenda-design.md` (seções 5 — C1–C10 — e 6.8)

## Global Constraints

- Contrato da API (`/api/contacts`):
  - `GET ?page&pageSize&search&sortBy(name|email|createdAt)&descending` → `{ items: Contact[], page, pageSize, totalCount, totalPages }`; favoritos sempre primeiro (o servidor ordena).
  - `Contact = { id, name, email, phone, phoneFormatted, isFavorite, createdAt, updatedAt, version }`.
  - `POST {name,email,phone,isFavorite}` → 201 `Contact`; `PUT /{id} {name,email,phone,version}` → 200 `Contact`; `PATCH /{id}/favorite` → 200 `Contact`; `DELETE /{id}` → 204; `GET /{id}/history` → `[{ id, action: Created|Updated|FavoriteToggled|Deleted, payload: string(JSON camelCase do evento), occurredAt }]` em ordem cronológica.
  - 409 de duplicidade: `detail` = `"Você já possui um contato com este e-mail."` ou `"Você já possui um contato com este telefone."`; 409 de concorrência: `"O contato foi alterado por outra operação. Recarregue e tente novamente."`; 404 quando o contato não existe mais.
- Paginação: 10 por página (opções 10/20/50); busca com debounce de 300 ms, máx. 100 caracteres, volta à página 1.
- Telefone (espelho de `PhoneNumber`): só dígitos; `55` + 10/11 dígitos → remove o `55`; precisa ter 10 ou 11 dígitos; DDD 11–99 sem terminar em 0; com 11 dígitos o 3º é `9`. Mensagens: `"O telefone é obrigatório."`, `"O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular)."`, `"O DDD informado é inválido."`, `"Celular deve começar com 9 após o DDD."`. Exibição `(11) 91234-5678` / `(11) 3456-7890`.
- Nenhum componente mostra toast para erro 401 (o interceptor já redireciona). Erros de rede/5xx → toast de erro com a mensagem do `ApiError`.
- Datas em pt-BR (`Intl.DateTimeFormat('pt-BR', { dateStyle: 'short', timeStyle: 'short' })`).
- Testes de lógica (telefone, schema, `useContacts`, descrição do histórico) neste lote com TDD; testes de componentes no lote 9. `type-check`, `lint` e `build` limpos.

## Review Focus

1. Digitar rápido na busca → só a resposta da última busca aparece (respostas atrasadas são descartadas) e a página volta para 1.
2. Excluir o último contato da última página → a tabela volta para a página anterior em vez de mostrar uma página vazia.
3. Editar um contato que outra aba alterou (409) → mensagem no diálogo com opção de recarregar; contato excluído por outra aba (404) → toast, diálogo fecha e a lista recarrega.
4. E-mail ou telefone duplicado (409) → erro no campo certo, não genérico.
5. Colar `+55 (11) 91234-5678` no telefone → vira `(11) 91234-5678` e é enviado como `11912345678`; fixo de 10 dígitos formata como `(11) 3456-7890`.

---

## Estrutura de arquivos

```
frontend/src/
├── lib/phone.ts                         # onlyDigits, normalizePhone, formatPhone (parcial, para digitação)
├── validation/contact.ts                # phoneRule, contactSchema
├── api/contacts.ts                      # tipos + contactsApi
├── composables/useContacts.ts           # listagem + ações
├── composables/useDebouncedRef.ts
├── components/contacts/
│   ├── history.ts                       # describeHistoryEntry (texto + ícone por ação)
│   ├── ContactToolbar.vue  ContactTable.vue  FavoriteToggle.vue  PhoneInput.vue
│   ├── ContactFormDialog.vue  ContactHistoryDrawer.vue  ConfirmDelete.vue
└── pages/ContactsPage.vue
```

---

### Task 1: Telefone e schema do contato

**Files:** Create: `src/lib/phone.ts`, `src/validation/contact.ts`. Tests: `src/lib/__tests__/phone.spec.ts`, `src/validation/__tests__/contact.spec.ts`.

**Interfaces:**
- Produces:
  - `onlyDigits(value: string): string`; `normalizePhone(value: string): string` (dígitos, remove `55` inicial quando sobram 10/11); `formatPhone(value: string): string` — formata progressivamente: `''`→`''`, `'1'`→`'(1'`, `'11'`→`'(11'`, `'119'`→`'(11) 9'`, 10 dígitos→`(11) 3456-7890`, 11→`(11) 91234-5678`; mais de 11 dígitos após normalizar → corta em 11.
  - `phoneRule` (Zod, transforma em dígitos normalizados, mensagens das Global Constraints, primeiro erro só); `contactSchema = z.object({ name: nameRule, email: emailRule, phone: phoneRule, isFavorite: z.boolean() })`; `type ContactInput = z.output<typeof contactSchema>`.
- [ ] **Step 1: Testes que falham** — `phone.spec`: casos de `formatPhone` acima; `normalizePhone('+55 (11) 91234-5678') === '11912345678'`; `normalizePhone('5511')` não remove (sobram 2). `contact.spec`: válido normaliza telefone; vazio → obrigatório; `'1191234567'`(10, DDD 11 fixo começando 9) passa; `'119123456'` → tamanho; `'1091234-5678'` → DDD; `'2081234567'`→ DDD (termina em 0); `'11812345678'` → celular; `'+55 11 91234-5678'` passa; nome/e-mail reusam as regras do lote 7 (um caso cada).
- [ ] **Step 2: Rodar e ver falhar.** **Step 3: Implementar.** **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(front): regras de telefone e schema do contato`

---

### Task 2: API de contatos e `useContacts`

**Files:** Create: `src/api/contacts.ts`, `src/composables/useContacts.ts`, `src/composables/useDebouncedRef.ts`. Test: `src/composables/__tests__/useContacts.spec.ts`.

**Interfaces:**
- Consumes: `http` (lote 7), `ApiError`, `ContactInput` (Task 1).
- Produces:
  - `api/contacts.ts`: `Contact`, `PagedResult<T>`, `ContactHistoryEntry`, `SortField = 'name'|'email'|'createdAt'`, `ContactQuery { page; pageSize; search; sortBy: SortField; descending }`; `contactsApi.list(q, signal?)`, `get(id)`, `create(input)`, `update(id, input & { version })`, `toggleFavorite(id)`, `remove(id)`, `history(id)` (todos `Promise` dos tipos acima; `search` vazio não é enviado).
  - `useContacts()` → `{ items: Ref<Contact[]>, totalCount: Ref<number>, loading: Ref<boolean>, query: Reactive<ContactQuery>, load(): Promise<void>, setSearch(term), setPage(page, pageSize), setSort(field, descending), create(input), update(contact, input), toggleFavorite(contact), remove(contact) }`.
    - `load` cancela a requisição anterior (`AbortController`) e ignora respostas antigas (contador de requisição); erros que não sejam 401 nem cancelamento → `lastError: Ref<ApiError|null>` (a página mostra o toast).
    - `setSearch` aplica `trim`, limita a 100 caracteres, volta à página 1 e recarrega; `setPage`/`setSort` recarregam (`setSort` volta à página 1).
    - `create`/`update`/`remove` recarregam a lista após sucesso e propagam `ApiError`; `remove` do último item de uma página > 1 → volta uma página. `toggleFavorite` recarrega (o favorito muda de posição).
  - `useDebouncedRef<T>(source: Ref<T>, delayMs: number): Ref<T>`.
- [ ] **Step 1: Testes que falham** (`vi.mock('@/api/contacts')`):
  - `load` envia `{ page:1, pageSize:10, search:'', sortBy:'name', descending:false }` e preenche `items`/`totalCount`.
  - `setSearch('  ana  ')` na página 3 → página 1, `search:'ana'`; termo de 150 caracteres → 100.
  - Resposta lenta da 1ª busca chegando depois da 2ª é ignorada (duas promises controladas manualmente).
  - `setSort('email', true)` → página 1, `sortBy:'email'`, `descending:true`.
  - `remove` do único item da página 2 → próxima chamada com `page:1`.
  - `create` rejeitado com `ApiError` 409 → propaga e não recarrega.
  - erro 500 no `load` → `lastError` preenchido; erro 401 → `lastError` continua `null`.
  - `useDebouncedRef` (fake timers): só atualiza 300 ms após a última mudança.
- [ ] **Step 2: Rodar e ver falhar.** **Step 3: Implementar.** **Step 4: Rodar** → PASS.
- [ ] **Step 5: Commit** — `feat(front): API de contatos e composable de listagem`

---

### Task 3: Componentes de contatos

**Files:** Create: `components/contacts/{history.ts, FavoriteToggle.vue, PhoneInput.vue, ContactToolbar.vue, ContactTable.vue, ContactFormDialog.vue, ContactHistoryDrawer.vue, ConfirmDelete.vue}`. Test: `components/contacts/__tests__/history.spec.ts`.

**Interfaces:**
- Consumes: `Contact`, `ContactHistoryEntry`, `contactsApi.history` (Task 2); `contactSchema`, `formatPhone` (Task 1); `useFormErrors` (lote 7).
- Produces:
  - `history.ts`: `describeHistoryEntry(entry): { label: string; icon: string; severity: 'success'|'info'|'warn'|'danger'; details: string[] }` — `Created` → "Contato criado" + Nome/E-mail/Telefone (formatado)/"Favorito: sim|não"; `Updated` → "Dados atualizados" + Nome/E-mail/Telefone; `FavoriteToggled` → "Marcado como favorito" | "Removido dos favoritos"; `Deleted` → "Contato excluído"; payload inválido ou ação desconhecida → label = ação, `details: []` (sem lançar).
  - `FavoriteToggle` (props `active`, `loading`; emit `toggle`): botão texto/rounded com `pi-star-fill` (cor amarela) ou `pi-star`, `aria-pressed`, `aria-label` "Marcar como favorito"/"Remover dos favoritos".
  - `PhoneInput` (`v-model: string` com os dígitos; props `invalid`, `inputId`): `InputText` exibindo `formatPhone`, `inputmode="tel"`, `autocomplete="tel"`, emite só dígitos normalizados (máx. 11).
  - `ContactToolbar` (prop `search`; emits `update:search`, `create`): campo com ícone de busca, placeholder "Buscar por nome, e-mail ou telefone", debounce 300 ms (via `useDebouncedRef`), botão "Novo contato".
  - `ContactTable` (props `items`, `totalCount`, `loading`, `page`, `pageSize`, `sortBy`, `descending`, `busyIds: Set<string>`; emits `page(page, pageSize)`, `sort(field, descending)`, `toggle-favorite(c)`, `edit(c)`, `history(c)`, `delete(c)`): `DataTable` `lazy`, `paginator`, `rowsPerPageOptions [10,20,50]`, `totalRecords`, `first = (page-1)*pageSize`, colunas ★, Nome, E-mail, Telefone (`phoneFormatted`), Criado em (ordenáveis: nome, e-mail, criado em), ações (lápis/relógio/lixeira com tooltip); estado vazio "Nenhum contato encontrado." e responsivo (`scrollable`).
  - `ContactFormDialog` (props `visible`, `contact: Contact | null`, `save: (input: ContactInput) => Promise<void>`; emits `update:visible`, `reload`): título "Novo contato"/"Editar contato"; campos Nome, E-mail, Telefone (`PhoneInput`), Favorito (`ToggleSwitch`, só na criação); valida com `contactSchema`; `save` rejeitado → 409 com "e-mail" no texto → campo `email`, com "telefone" → `phone`, concorrência → mensagem geral + botão "Recarregar" (emite `reload` e fecha); 404 → toast "Este contato não existe mais." + `reload` + fecha; 0/5xx → toast; ao abrir, preenche com o contato (ou vazio) e limpa erros.
  - `ContactHistoryDrawer` (props `visible`, `contact: Contact | null`; emit `update:visible`): `Drawer` à direita, título "Histórico — {nome}", carrega `contactsApi.history` ao abrir, `Skeleton` enquanto carrega, `Timeline` com ícone/label/data/detalhes (mais recente primeiro), estado vazio "Nenhum registro ainda. O histórico é gravado pelo Worker e pode levar alguns segundos." e erro (não-401) em `Message`.
  - `ConfirmDelete`: `<ConfirmDialog group="delete">` + `useConfirmDelete()` → `confirmDelete(contact, onAccept)` com header "Excluir contato", mensagem `Excluir "{nome}"? Esta ação não pode ser desfeita.`, botões "Excluir" (danger) / "Cancelar".
- [ ] **Step 1: Teste que falha** — `history.spec`: os quatro tipos com os textos acima (telefone formatado no `Created`), payload `"{inválido"` e ação `"Outro"` sem lançar.
- [ ] **Step 2: Rodar e ver falhar.** **Step 3: Implementar** `history.ts` (PASS) e os componentes.
- [ ] **Step 4: Verificar** — `type-check`, `lint`, `build`, `vitest run` limpos.
- [ ] **Step 5: Commit** — `feat(front): componentes de contatos e histórico`

---

### Task 4: `ContactsPage` e verificação no navegador

**Files:** Modify: `src/pages/ContactsPage.vue`.

**Interfaces:**
- Consumes: tudo das Tasks 2–3.
- Produces: página com cabeçalho "Meus contatos" + total ("N contato(s)"), `ContactToolbar`, `ContactTable`, `ContactFormDialog`, `ContactHistoryDrawer`, `ConfirmDelete`; `load()` no `onMounted`; toasts: "Contato criado."/"Contato atualizado."/"Contato excluído."/favorito ("Adicionado aos favoritos."/"Removido dos favoritos."); `lastError` (não-401) → toast; `busyIds` evita clique duplo no favorito/exclusão; excluir pelo diálogo de confirmação; 404 em favoritar/excluir → toast "Este contato não existe mais." + recarrega.

- [ ] **Step 1: Implementar.**
- [ ] **Step 2: Verificar estático** — `type-check`, `lint`, `build`, `vitest run`.
- [ ] **Step 3: Verificar no navegador** — Postgres + RabbitMQ + API + Worker + `npm run dev`; roteiro com Playwright (Chromium headless instalado no scratchpad, **fora do repositório**): cadastrar usuário; criar 12 contatos (via API) e conferir paginação 10 + 2; buscar "ana" (só os correspondentes); ordenar por e-mail; criar pelo diálogo com telefone colado `+55 (11) 91234-5678`; duplicar e-mail → erro no campo; editar; favoritar → sobe para o topo; abrir histórico → entradas aparecem; excluir o único da página 2 → volta à página 1; capturas de tela (claro/escuro, 1280 px e 390 px) inspecionadas.
- [ ] **Step 4: Commit** — `feat(front): tela de contatos`
