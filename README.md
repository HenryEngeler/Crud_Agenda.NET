# Agenda de Contatos

[![CI](https://github.com/HenryEngeler/Crud_Agenda.NET/actions/workflows/ci.yml/badge.svg)](https://github.com/HenryEngeler/Crud_Agenda.NET/actions/workflows/ci.yml)

CRUD de contatos (nome, e-mail e telefone) com autenticação, feito como desafio técnico:
**API em .NET 10** (Clean Architecture + CQRS), **front em Vue 3 + PrimeVue**, **PostgreSQL**,
**RabbitMQ** com um Worker de auditoria e tudo empacotado em **Docker**.

| Pedido no desafio | Como foi atendido |
|---|---|
| .NET 6+ | .NET 10 (ASP.NET Core Web API + Worker Service) |
| Vue.js com PrimeVue | Vue 3.5 + TypeScript + PrimeVue 4 (tema Aura, claro/escuro, pt-BR) |
| Regras de negócio e validações | Value objects no domínio + FluentValidation na API + Zod no front ([regras](#regras-de-negócio)) |
| Repositórios, services, controllers, interfaces, DI | Repositórios EF, ports na Application, serviços de infraestrutura, controllers finos, tudo por DI |
| Entity Framework | EF Core 10 + Npgsql (escrita, migrations, concorrência otimista) |
| Bibliotecas acessórias | Dapper (leitura), Mapperly (mapeamento), FluentValidation, MediatR |
| Swagger | Swashbuckle com esquema Bearer e comentários XML |
| Clean code e cobertura de testes | 224 testes no backend (98% de linhas), 181 no front (91% de linhas), rodando no CI |
| Diferencial: CQRS | Commands (EF) e queries (Dapper) separados via MediatR |
| Diferencial: autenticação/segurança | JWT, hash de senha, isolamento por usuário |
| Diferencial: RabbitMQ | Eventos de contato → Worker grava o histórico (com DLQ) |
| Diferencial: testes no front | Vitest + Vue Test Utils (unidade e componentes) |
| Diferencial: Dockerfile | Dockerfiles da API, do Worker e do front + `docker-compose.yml` |

## Sumário

- [Como rodar com Docker](#como-rodar-com-docker)
- [Desenvolvimento local](#desenvolvimento-local)
- [Testes](#testes)
- [Arquitetura](#arquitetura)
- [Regras de negócio](#regras-de-negócio)
- [API](#api)
- [Decisões técnicas e trade-offs](#decisões-técnicas-e-trade-offs)
- [Segurança](#segurança)
- [Evoluções](#evoluções)

## Como rodar com Docker

Pré-requisito: Docker com o plugin Compose.

```bash
git clone https://github.com/HenryEngeler/Crud_Agenda.NET.git
cd Crud_Agenda.NET
docker compose up --build
```

Quando tudo estiver de pé (Postgres, RabbitMQ e API saudáveis; o Worker e o front sobem depois da API):

| O quê | Endereço |
|---|---|
| Aplicação | http://localhost:8080 |
| Swagger | http://localhost:5080/swagger |
| Painel do RabbitMQ | http://localhost:15672 (usuário `agenda`, senha `agenda`) |

Crie uma conta na tela de cadastro e comece a usar. As migrations são aplicadas pela API ao subir.

- **Não precisa de `.env`:** o compose tem padrões para uso local. Para trocar senhas, o segredo JWT ou
  as portas: `cp .env.example .env` e edite (o arquivo explica cada variável).
- As portas são publicadas só em `127.0.0.1` (não ficam acessíveis pela rede). Postgres e a porta AMQP
  do RabbitMQ **não** são publicados, para não conflitar com serviços que você já tenha rodando. Para abrir o banco: `docker compose exec postgres psql -U agenda agenda`.
- Parar e apagar os dados: `docker compose down -v`.

## Desenvolvimento local

Pré-requisitos: .NET 10 SDK, Node 24.12+ (ou 22.18+) e Docker (para Postgres e RabbitMQ).

```bash
# 1. Postgres e RabbitMQ (mesmas credenciais do appsettings.json e appsettings.Development.json)
docker run -d --rm --name agenda-pg -p 5432:5432 \
  -e POSTGRES_USER=agenda -e POSTGRES_PASSWORD=agenda -e POSTGRES_DB=agenda postgres:17-alpine
docker run -d --rm --name agenda-mq -p 5672:5672 -p 15672:15672 \
  -e RABBITMQ_DEFAULT_USER=agenda -e RABBITMQ_DEFAULT_PASS=agenda rabbitmq:4-management-alpine

# 2. API em http://localhost:5080 (Swagger em /swagger) — aplica as migrations ao subir
dotnet run --project backend/src/Agenda.Api --launch-profile http

# 3. Worker de auditoria (outro terminal)
dotnet run --project backend/src/Agenda.Worker

# 4. Front em http://localhost:5173 (outro terminal) — o Vite repassa /api para a porta 5080
cd frontend && npm ci && npm run dev
```

Em desenvolvimento, o segredo JWT vem de `appsettings.Development.json` (valor só para uso local).
Sem `RabbitMq:HostName`, a API funciona normalmente e apenas loga os eventos; o Worker exige o RabbitMQ.

## Testes

O **CI (GitHub Actions)** roda a cada push na `main` e em pull requests, em três jobs paralelos:
backend (testes + meta de cobertura), front (lint, type-check, testes + meta de cobertura, build) e
Docker (`docker compose up --wait` + teste de fumaça pelo nginx: cadastro, contato e histórico gravado
pelo Worker — [`.github/scripts/smoke.sh`](.github/scripts/smoke.sh)). Os relatórios de cobertura
ficam como artefatos de cada execução.

**Backend** (xUnit, Shouldly, NSubstitute, Testcontainers) — **precisa de Docker** rodando, porque os
testes de integração sobem PostgreSQL e RabbitMQ reais em containers:

```bash
dotnet test backend/Agenda.slnx      # 224 testes
backend/scripts/coverage.sh          # testes + relatório em backend/coverage/report/index.html
```

O script falha se Domain ou Application ficarem abaixo de 80% de linhas (`COVERAGE_MIN` muda a meta).
Hoje: Domain 96,9%, Application 99,6%, Api 98,9%, Infrastructure 97,4% (total 98,1%).

| Projeto | O que cobre |
|---|---|
| `Agenda.Domain.Tests` | Value objects e invariantes de `Contact`/`User`, casos-limite das regras C2–C4 |
| `Agenda.Application.Tests` | Handlers (sucesso, duplicidade, não encontrado, isolamento), validators, behaviors |
| `Agenda.Infrastructure.Tests` | Repositórios, queries Dapper, concorrência `xmin`, JWT, publisher/consumer RabbitMQ (incluindo queda do broker e do banco, DLQ e idempotência) |
| `Agenda.Api.IntegrationTests` | `WebApplicationFactory` + Postgres real: fluxos completos, 400/401/404/409, tokens forjados, concorrência e o pipeline API → RabbitMQ → Worker |

**Front** (Vitest, Vue Test Utils, jsdom):

```bash
cd frontend
npm run test:unit -- --run           # 181 testes
npm run test:coverage                # meta: 80% de linhas e funções (hoje 91% / 83%)
npm run type-check && npm run lint
```

Cobrem validação (Zod), telefone, cliente HTTP e interceptors, store de autenticação, guard de rota,
composables e os componentes (formulários de login/cadastro, tabela, busca, diálogo de contato,
histórico, página de contatos).

## Arquitetura

```
backend/
├── src/
│   ├── Agenda.Domain/          entidades, value objects, eventos e exceções de domínio (sem dependências)
│   ├── Agenda.Application/     CQRS (MediatR), validators, DTOs, mapeamentos e interfaces (ports)
│   ├── Agenda.Infrastructure/  EF Core, Dapper, JWT, hash de senha, RabbitMQ (publisher e consumer)
│   ├── Agenda.Api/             controllers, tratamento de erros (ProblemDetails), Swagger, auth
│   └── Agenda.Worker/          consome os eventos e grava o histórico
└── tests/                      um projeto de testes por camada + integração
frontend/                       Vue 3 + Vite + TypeScript + PrimeVue + Pinia + Vue Router
docker-compose.yml              postgres, rabbitmq, api, worker, web
```

Dependências: `Domain ← Application ← Infrastructure ← Api/Worker`.

### Fluxo de uma escrita

```
HTTP → Controller → MediatR → LoggingBehavior → ValidationBehavior (FluentValidation)
     → Handler (caso de uso) → Contact (invariantes no domínio) → Repositório EF → UnitOfWork.Commit
     → eventos de domínio publicados no RabbitMQ → resposta (DTO via Mapperly)
```

- **Escrita** pelo EF Core: repositórios + Unit of Work, índices únicos `(user_id, email)` e
  `(user_id, phone)`, concorrência otimista pela coluna `xmin` do Postgres.
- **Leitura** pelo Dapper (`ContactQueries`): SQL parametrizado, busca com `ILIKE` em nome/e-mail e
  por dígitos no telefone, ordenação só por campos de uma lista permitida.
- **Erros** viram ProblemDetails: 400 com erros por campo, 401, 404, 409 e 500 sem detalhes internos.

### Mensageria e auditoria

```
API ──publica──▶ exchange agenda.contacts (topic)
                   │  contact.created | contact.updated | contact.favorite-toggled | contact.deleted
                   ▼
                 fila agenda.contacts.audit ──▶ Worker ──▶ tabela contact_audit_logs
                   │ (mensagem inválida)
                   ▼
                 agenda.contacts.dlx (fanout) ──▶ agenda.contacts.audit.dlq
```

- **Publisher:** publisher confirms, timeout de 3 s e circuit breaker de 5 s quando o broker cai.
  Falha de publicação é logada e **não** derruba a requisição.
- **Worker:** prefetch 10 e ack manual; se o broker cancelar o consumidor (ex.: fila removida) ou
  fechar o canal, ele se inscreve de novo. O `MessageId` (Guid v7) é a chave primária do log
  (`ON CONFLICT DO NOTHING`), então mensagens reentregues não duplicam o histórico. Mensagem
  inválida (ou dado rejeitado pelo banco) vai para a DLQ; erro transitório (banco fora) volta para a
  fila após 2 s; queda do RabbitMQ reconecta a cada 5 s.
- O usuário vê o histórico no painel "Histórico" de cada contato.

### Front

- **PrimeVue:** DataTable paginada/ordenada no servidor, Dialog, Drawer, Timeline, ConfirmDialog,
  Toast, Password, ToggleSwitch, tema claro/escuro e textos em pt-BR.
- **Estado e rotas:** Pinia (sessão persistida com validação), guard de rota com `redirect`, aviso de
  sessão expirada.
- **HTTP:** Axios com o token no header; 401 fora das rotas de auth desloga e volta ao login;
  ProblemDetails vira erro por campo nos formulários.
- **Validação:** Zod com as mesmas mensagens do backend (feedback imediato, servidor continua a
  autoridade).
- **UX:** busca com debounce, favoritos no topo, telefone com máscara própria, "Recarregar" no
  conflito de versão, layout responsivo (telefone sob o nome em telas estreitas).

## Regras de negócio

O desafio deixa as regras a critério do candidato; estas foram definidas no projeto.

**Usuário / autenticação**
- **U1.** Cadastro com nome, e-mail e senha. O e-mail é único no sistema.
- **U2.** Senha com no mínimo 8 caracteres, ao menos 1 maiúscula, 1 minúscula e 1 dígito. Guardada
  como hash (`PasswordHasher<T>` do ASP.NET Core Identity, sem o restante do Identity).
- **U3.** O login devolve um JWT válido por 60 min. Todas as rotas de contatos exigem o token.
- **U4.** O cadastro também devolve o token (entra direto). Login inválido responde 401 com mensagem
  genérica, sem revelar se o e-mail existe.

**Contato**
- **C1. Isolamento:** cada usuário só vê e altera os próprios contatos. O contato de outro usuário
  responde 404 (não 403, para não revelar que existe).
- **C2. Nome:** obrigatório, 3 a 100 caracteres, só letras (com acento), espaços, apóstrofo e hífen.
  Espaços duplicados e das pontas são removidos.
- **C3. E-mail:** obrigatório, formato válido, até 150 caracteres, guardado em minúsculas.
- **C4. Telefone:** obrigatório, padrão brasileiro, guardado só com dígitos: 10 (fixo) ou 11 (celular).
  DDD de 11 a 99 sem terminar em 0; celular começa com 9 após o DDD. Exibido como `(11) 91234-5678`.
- **C5. Unicidade por usuário:** o mesmo usuário não pode ter dois contatos com o mesmo e-mail nem com
  o mesmo telefone (409). Usuários diferentes podem.
- **C6. Favorito:** marcar/desmarcar dedicado; favoritos sempre aparecem primeiro, em qualquer ordenação.
- **C7. Concorrência otimista:** a edição envia a versão lida; se o contato mudou nesse meio-tempo, 409.
- **C8. Exclusão:** física (hard delete); o histórico de auditoria permanece.
- **C9. Listagem:** paginada (padrão 10, máximo 50), busca em nome/e-mail/telefone (telefone comparado
  pelos dígitos) e ordenação por nome, e-mail ou data de criação.
- **C10. Auditoria:** criar, editar, favoritar e excluir publicam um evento; o Worker grava o histórico,
  que o usuário consulta por contato.

C2–C4 são garantidas no **domínio** (invariantes) e no **FluentValidation** (mensagens amigáveis por
campo); o front repete essas regras para dar retorno imediato. C5 é verificada nos handlers e garantida
pelos índices únicos do banco (duas requisições simultâneas também resultam em 409).

## API

Todas as rotas de contatos exigem `Authorization: Bearer <token>` (obtido no cadastro ou no login).
No Swagger, use o botão **Authorize**.

| Método | Rota | Descrição |
|---|---|---|
| POST | `/api/auth/register` | Cria a conta e devolve token + usuário (409 se o e-mail já existe) |
| POST | `/api/auth/login` | Devolve token + usuário (401 genérico se inválido) |
| GET | `/api/contacts?search=&page=1&pageSize=10&sortBy=name&descending=false` | Lista paginada (`sortBy`: `name`, `email`, `createdAt`) |
| GET | `/api/contacts/{id}` | Detalha um contato |
| POST | `/api/contacts` | Cria (`name`, `email`, `phone`, `isFavorite`) → 201 |
| PUT | `/api/contacts/{id}` | Atualiza (`name`, `email`, `phone`, `version`) → 409 se a versão mudou |
| PATCH | `/api/contacts/{id}/favorite` | Marca/desmarca favorito |
| DELETE | `/api/contacts/{id}` | Exclui → 204 |
| GET | `/api/contacts/{id}/history` | Histórico do contato (gravado pelo Worker) |
| GET | `/health` | Health check (inclui o banco) |

Erros seguem o ProblemDetails (RFC 9457, sucessora da 7807), com chaves em camelCase, por exemplo:

```json
{ "title": "Dados inválidos.", "status": 400,
  "errors": { "phone": ["O telefone deve ter DDD + 8 dígitos (fixo) ou DDD + 9 dígitos (celular)."] } }
```

## Decisões técnicas e trade-offs

- **Handlers como casos de uso, sem `ContactService`.** Com CQRS, cada command/query já é um caso de
  uso; uma camada `ContactService` só repassaria chamadas. Os "services" do enunciado aparecem como
  serviços de infraestrutura atrás de interfaces (`ITokenService`, `IPasswordHasher`, `IEventPublisher`).
- **Mapperly no lugar do AutoMapper.** O AutoMapper passou a ter licença comercial e teve alerta de
  vulnerabilidade; o Mapperly gera o mapeamento em tempo de compilação (mapeamento incompleto vira
  erro de build, sem reflexão).
- **MediatR fixo na 12.5.0**, a última versão com licença livre.
- **`RabbitMQ.Client` direto, sem MassTransit** (as versões novas do MassTransit são comerciais). A
  topologia, a DLQ, a reconexão e a idempotência estão implementadas e testadas.
- **Sem outbox.** O evento é publicado depois do commit; se o broker cair nesse instante, aquele
  registro do histórico se perde (o contato em si está salvo). O outbox resolveria isso e é a
  primeira evolução listada.
- **EF Core para escrita e Dapper para leitura** — o EF cuida de invariantes, migrations e
  concorrência; o Dapper deixa a listagem com busca e ordenação em SQL explícito e rápido.
- **Histórico de contato de outro usuário responde `[]`**, não 404: a consulta filtra pelo usuário
  logado, então não há como descobrir se o id existe. O mesmo vale para contatos já excluídos
  (o histórico continua disponível para o dono).
- **Swagger ligado em todos os ambientes**, de propósito, para facilitar a avaliação (inclusive no Docker).
- **Telefone com máscara própria (`PhoneInput`)** em vez do `InputMask` do PrimeVue: o InputMask tem
  máscara fixa e não alterna bem entre fixo (10 dígitos) e celular (11); o componente próprio formata
  enquanto digita, aceita colar `+55 ...` e mantém o cursor no lugar.
- **409 de duplicidade mapeado para o campo pelo texto da mensagem** ("...e-mail." / "...telefone.").
  Funciona porque as mensagens são fixas e testadas; um código de erro no ProblemDetails seria mais
  robusto.
- **Sem `ForwardedHeaders`.** Nada na API usa o IP do cliente nem o esquema (sem redirect HTTPS nem
  URLs absolutas); confiar em `X-Forwarded-*` sem necessidade só abriria espaço para falsificação.
- **No Docker, o front e a API ficam na mesma origem** (o nginx serve o SPA e repassa `/api`), então
  não há CORS nem token exposto a outra origem; o nginx resolve o nome da API de novo a cada 10 s.

## Segurança

- JWT HS256 com emissor, audiência e expiração validados; segredo com no mínimo 32 caracteres,
  validado na inicialização (a API não sobe sem ele).
- Senhas com `PasswordHasher<T>` (PBKDF2); login com mensagem genérica.
- Isolamento por usuário em todas as consultas e comandos (404 para recursos de outros usuários).
- SQL sempre parametrizado; ordenação por lista permitida.
- Containers .NET sem root; segredos por variável de ambiente; `.env` fora do git; o
  `appsettings.Development.json` não entra nas imagens.
- nginx sem versão no cabeçalho `Server` e com Content-Security-Policy (só recursos da própria origem;
  estilos inline liberados porque o PrimeVue injeta o tema em tempo de execução), `X-Frame-Options`,
  `X-Content-Type-Options` e `Referrer-Policy`.
- O segredo de `appsettings.Development.json` e os padrões do `docker-compose.yml` são **apenas para
  uso local** — em qualquer outro ambiente, defina `JWT_SECRET` (ex.: `openssl rand -base64 48`).

## Evoluções

- Outbox transacional para garantir a entrega dos eventos.
- Refresh token e revogação de sessão.
- Testes end-to-end no navegador (Playwright) no CI — o fluxo completo foi verificado com um roteiro
  Playwright contra a stack do Docker, mas ele não está versionado; o CI cobre o fluxo pela API.
- Código de erro no ProblemDetails para os conflitos de duplicidade.
