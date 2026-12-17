# Ledger

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/C%23-239120?logo=csharp&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-4169E1?logo=postgresql&logoColor=white)
![JWT](https://img.shields.io/badge/Auth-JWT-000000?logo=jsonwebtokens&logoColor=white)
![xUnit](https://img.shields.io/badge/Testes-xUnit%20%2B%20Testcontainers-5C2D91)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)

API REST de livro-razão (ledger) em .NET 10 com PostgreSQL. Contas, transferências, depósitos e saques em **partidas dobradas**, com o saldo protegido contra operações simultâneas na mesma conta. Acompanha um front simples em HTML e JavaScript.

## Destaques

- **Concorrência testada**: 10 saques simultâneos numa conta com saldo para um só, e só um é aprovado (lock pessimista com `SELECT ... FOR UPDATE`, sempre na mesma ordem para não dar deadlock).
- **Partidas dobradas e histórico imutável**: toda operação grava um par débito/crédito; lançamento nunca é editado nem apagado, erro se corrige com estorno.
- **Clean Architecture + DDD**: o domínio não depende de EF Core nem de ASP.NET, e a `Conta` é um agregado que protege as próprias regras.
- **Segurança em camadas**: JWT com refresh token de uso único, bloqueio por senhas erradas, headers de segurança, CSP no front e limite de tamanho nos campos ([detalhes](#segurança)).
- **246 testes**, incluindo integração com PostgreSQL de verdade via Testcontainers.
- **Sobe com um comando**: `docker compose up` cria o banco, aplica as migrations e sobe a API e o front ([como rodar](#como-rodar)).
- **Erros em `ProblemDetails`** e **log estruturado** com Serilog, sem dados pessoais.

## Arquitetura

```mermaid
flowchart LR
    Front["Ledger.Front<br/>HTML + JS"] -->|HTTPS + JWT| Api["Ledger.Api<br/>controllers, auth, erros"]
    Api --> App["Ledger.Application<br/>casos de uso, DTOs"]
    App --> Domain["Ledger.Domain<br/>Conta, Lancamento, regras"]
    Infra["Ledger.Infrastructure<br/>EF Core, Identity, JWT"] --> App
    Infra --> Domain
    Infra --> DB[(PostgreSQL)]
    Api -.registra.-> Infra
```

As dependências apontam para dentro: o `Domain` não conhece ninguém, e a `Infrastructure` implementa as interfaces que o `Domain` e a `Application` definem.

### Como uma transferência acontece

```mermaid
sequenceDiagram
    participant C as Cliente
    participant A as API
    participant T as Transferir
    participant DB as PostgreSQL

    C->>A: POST /Lancamento (Bearer JWT)
    A->>A: valida o DTO (400 se inválido)
    A->>T: ExecutarAsync
    T->>DB: BEGIN
    T->>DB: SELECT ... FOR UPDATE nas duas contas, em ordem de número
    Note over DB: outra operação nessas contas espera aqui
    T->>T: conta.Debitar / conta.Creditar (regras de saldo)
    T->>DB: grava os 2 lançamentos e os saldos novos
    T->>DB: COMMIT (libera as contas)
    A-->>C: 200 com o par de lançamentos
```

## Decisões técnicas

| Decisão | Por quê | Custo |
| --- | --- | --- |
| **Saldo guardado na `Conta`**, alterado só por `Debitar`/`Creditar` | A conta aplica as regras de saldo sozinha, sem consultar o banco, e a consulta não precisa somar o extrato inteiro | O saldo pode divergir da soma dos lançamentos. Por isso os dois são gravados na mesma transação, e os testes conferem que batem |
| **Lock pessimista** (`FOR UPDATE`), sempre em ordem de número da conta | Na mesma conta o conflito é frequente; com lock otimista, muitas operações falhariam e precisariam de retry. A ordem fixa evita deadlock | Operações na mesma conta esperam em fila |
| **Conta Caixa** como contrapartida de depósito e saque | Mantém a partida dobrada sem exceção: o dinheiro sempre sai de uma conta e entra em outra | Todo depósito e saque trava a linha da Caixa, que vira um ponto de contenção |
| **Exceção de domínio** para regra violada, **Result** para resultado esperado | Invariante (saldo insuficiente, conta encerrada) não pode ser ignorada; "não encontrado" e "conflito" são respostas normais do fluxo | Dois mecanismos, unificados na resposta em `ProblemDetails` |
| **Casos de uso**: uma classe por operação, sem MediatR | Cada operação tem só as dependências que usa e muda sem afetar as outras | Mais arquivos, e alguns parecidos (`Depositar` e `Sacar`) |
| **Paginação no banco** (`Skip`/`Take`, máximo 100 por página) | Só as linhas da página saem do banco | Com milhões de linhas, paginação por cursor (keyset) seria mais rápida |
| **JWT próprio** (30 min), com o id e as roles do usuário, no lugar do token do Identity | É o padrão do mercado, e a API confere a assinatura sem consultar o banco a cada requisição | Não dá para cancelar um JWT antes de vencer, e uma role removida só deixa de valer no próximo token. Por isso ele dura pouco |
| **Refresh token opaco com rotação**, guardado como hash no usuário | Renova o acesso sem pedir a senha e pode ser revogado; um vazamento do banco não entrega tokens prontos | Um refresh token por usuário: um novo login derruba a renovação do anterior. Para vários aparelhos, seria uma tabela |
| **Política de autorização** (`AdministrarLancamentos`) no lugar da role direto no endpoint | A regra fica num lugar só e o nome diz o que a pessoa pode fazer | Mais um ponto de configuração |
| **`404` para conta de outro usuário** | Não revela que a conta existe | — |
| **Token em memória no front** (variável JavaScript, sem `localStorage`) | O token não fica salvo no navegador depois que a aba fecha | Recarregar a página pede login de novo |
| **Migrations aplicadas na inicialização da API**, antes dos seeds | O projeto sobe do zero sem rodar o `dotnet ef` na mão, e os testes de API cobrem esse caminho | Com várias réplicas subindo juntas, todas tentariam migrar. Nesse cenário, a migration iria para um passo separado do deploy |
| **Imagem da API em duas etapas** (SDK compila, runtime do ASP.NET roda) | A imagem final tem cerca de 390 MB, sem compilador nem código-fonte, e roda com um usuário sem privilégios de root | O primeiro build baixa a imagem do SDK, de mais de 1 GB |

## Segurança

| Ameaça | Defesa | Onde |
| --- | --- | --- |
| Força bruta na senha | Bloqueio de 5 minutos depois de 5 senhas erradas, com a mesma mensagem para e-mail ou senha inválidos | `AutenticacaoExtensions`, `AutenticacaoService` |
| Senha fraca | Mínimo de 8 caracteres, com maiúscula, minúscula, número e símbolo | `IdentityOptions` |
| Token roubado | JWT de 30 minutos; refresh token de uso único, por 120 minutos, guardado só como hash SHA-256 | `TokenService` |
| Acesso a dados de outro usuário | Cada conta pertence a um usuário; conta de outro responde `404`. Operações de administração exigem a política `AdministrarLancamentos` | Casos de uso, `Politicas` |
| SQL injection | Consultas em LINQ e o único SQL manual (`FOR UPDATE`) com `ExecuteSqlAsync` interpolado, que vira parâmetro | `ContaRepository` |
| Requisições gigantes | Tamanho máximo em todos os campos de texto; uma senha de 1 MB é barrada com `400` antes de o Identity calcular o hash | DTOs |
| XSS no front | Dados da API entram na tela com `textContent`, nunca `innerHTML`; a Content-Security-Policy bloqueia script inline e só deixa o JavaScript falar com a própria origem e com a API | `app.js`, `index.html` |
| Clickjacking, MIME sniffing, vazamento de URL | `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff`, `Referrer-Policy: no-referrer` em todas as respostas, inclusive `401` e `500` | `HeadersDeSegurancaExtensions` |
| Tráfego sem criptografia | Redirecionamento para HTTPS e HSTS fora de Development; o header `Server` não é enviado | `Program.cs` |
| Outro site chamando a API pelo navegador | CORS liberado só para as origens configuradas | `CorsExtensions` |
| Vazamento de segredos e dados pessoais | Chave do JWT e connection string no user-secrets ou, no Docker, num `.env` fora do Git e fora da imagem; CPF, nome, e-mail, senha e token nunca vão para o log | `appsettings`, `.env`, Serilog |
| Invasão do container | A API roda com um usuário sem root, numa imagem sem SDK nem código-fonte; as portas do banco, da API e do front só aceitam conexões da própria máquina (`127.0.0.1`) | `Dockerfile`, `docker-compose.yml` |

A CSP foi testada à mão: com `innerHTML` no lugar de `textContent`, uma conta chamada `<img src=x onerror=...>` executa o código sem a CSP e é bloqueada com ela.

## Testes

| Nível | Pasta | Testes | O que cobre |
| --- | --- | --- | --- |
| Unidade | `Unitarios/` | 157 | Agregado `Conta`, value objects, casos de uso (Unit of Work mockado), geração do JWT, validação dos DTOs, tradução de erros e conteúdo dos logs |
| Integração com o banco | `Integracao/BancoDeDados/` | 30 | Repositórios contra PostgreSQL: gravação, busca, paginação, bloqueio das contas, chaves estrangeiras e a sequence `TransacaoIdSeq` |
| Integração da API | `Integracao/Api/` | 59 | Endpoints por HTTP com token: autenticação, bloqueio, renovação, CORS, headers de segurança, status, `ProblemDetails`, validação, permissões, isolamento entre usuários e concorrência |

Os testes de concorrência disparam requisições simultâneas e conferem o banco no fim:
- 10 saques simultâneos com saldo para um só: só um é aprovado, e o saldo bate com a soma dos lançamentos.
- Transferências cruzadas entre duas contas ao mesmo tempo: todas aprovadas, com os saldos corretos.
- Depósito e encerramento ao mesmo tempo: nenhuma conta termina encerrada com saldo.

Os testes de integração sobem um PostgreSQL em container com o Testcontainers (não usam o banco de desenvolvimento), limpam os dados com o Respawn antes de cada teste e, no caso da API, sobem a aplicação em memória com a `WebApplicationFactory`, deixando a própria API criar as tabelas, como acontece no Docker.

```bash
dotnet test
```

Precisa do **Docker em execução**. O `global.json` configura o `dotnet test` para o Microsoft Testing Platform, usado pelo xUnit v3.

## Como rodar

### Com Docker (recomendado)

**Pré-requisito:** [Docker](https://docs.docker.com/get-docker/) com o Compose. Não precisa instalar .NET nem PostgreSQL.

**1.** Crie o `.env` a partir do exemplo e troque os dois valores (a chave do JWT precisa de no mínimo 32 caracteres; `openssl rand -base64 48` gera uma):

```bash
cp .env.example .env
```

**2.** Suba tudo:

```bash
docker compose up -d --build
```

| Serviço | Endereço | O que é |
| --- | --- | --- |
| `front` | `http://localhost:8081` | o front, servido por um nginx |
| `api` | `http://localhost:8080` | a API, construída pelo `Dockerfile` |
| `banco` | `localhost:5433` | o PostgreSQL 16, com os dados no volume `ledger-dados` |

A API só sobe depois que o banco responde ao healthcheck e, ao iniciar, aplica as migrations e cria a role `Admin` e a conta Caixa. No Docker ela roda como `Production`, então não tem Swagger: use o front ou o Postman.

Para parar, `docker compose down`. Os dados continuam no volume; `docker compose down -v` apaga o banco também.

### Sem Docker (pelo Rider ou pelo terminal)

**Pré-requisitos:** [.NET 10 SDK](https://dotnet.microsoft.com/download) e PostgreSQL.

**1. Configuração.** Os dados sensíveis ficam no [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) do `Ledger.Api`. Na raiz do repositório:

```bash
dotnet user-secrets set "ConnectionStrings:LedgerConnection" "Host=localhost;Port=5432;Database=ledger;Username=SEU_USUARIO;Password=SUA_SENHA" --project Ledger.Api
dotnet user-secrets set "AdminEmail" "seu-email@exemplo.com" --project Ledger.Api
dotnet user-secrets set "Jwt:Chave" "$(openssl rand -base64 64 | tr -d '\n')" --project Ledger.Api
```

`Jwt:Chave` assina os tokens (no mínimo 32 bytes) e nunca vai para o repositório. Emissor, destinatário e validades ficam na seção `Jwt` do `appsettings.json`, e as origens liberadas no CORS, em `Cors:OrigensPermitidas` do `appsettings.Development.json`. `AdminEmail` é o usuário promovido a `Admin` na inicialização (ele precisa já estar registrado). O user-secrets só é lido em Development; nos outros ambientes, use variáveis de ambiente (por exemplo, `ConnectionStrings__LedgerConnection`).

**2. API:**

```bash
dotnet dev-certs https --trust
dotnet run --project Ledger.Api --launch-profile https
```

A API sobe em `https://localhost:7251` e o Swagger fica em `https://localhost:7251/swagger`. Na inicialização, ela aplica as migrations pendentes e os seeds criam a role `Admin` e a conta Caixa.

**3. Front.** Sirva a pasta `Ledger.Front` numa das origens liberadas no CORS, por exemplo:

```bash
cd Ledger.Front && python3 -m http.server 5500 --bind 127.0.0.1
```

E abra `http://127.0.0.1:5500`. Pelo Rider, abrir o `index.html` no navegador também funciona (`localhost:63342`). O front faz login, criação de contas, depósito, saque e transferência, e renova o token sozinho quando ele vence.

**4. Primeiro uso pelo Swagger:**
1. `POST /auth/registrar` e depois `POST /auth/login`, os dois com `email` e `senha`; copie o `token`.
2. Clique em **Authorize** e cole o token (sem o prefixo `Bearer`). No Postman, use `Authorization: Bearer <token>`.
3. Crie uma conta (`POST /Conta`) e faça um depósito (`POST /Lancamento/deposito`).
4. Para virar `Admin`, registre o e-mail do `AdminEmail`, reinicie a API e faça login de novo.

## Tecnologias

- .NET 10, ASP.NET Core (Controllers), Entity Framework Core 10 com PostgreSQL (Npgsql)
- ASP.NET Core Identity (usuários, senhas e roles) com JWT (`JwtBearer`)
- Repository + Unit of Work, AutoMapper, FluentResults
- `IExceptionHandler` + `ProblemDetails`, Serilog, Swagger UI (Swashbuckle)
- Front em HTML, CSS e JavaScript puro (`fetch`)
- Docker (imagem em duas etapas) e Docker Compose com PostgreSQL e nginx
- Testes: xUnit v3, Moq, Bogus, Testcontainers (PostgreSQL), Respawn e `WebApplicationFactory`

<details>
<summary><strong>Endpoints</strong></summary>

Todos os endpoints de `Conta` e `Lancamento` exigem `Authorization: Bearer <token>`.

### Autenticação

| Método | Rota | Descrição |
| --- | --- | --- |
| POST | `/auth/registrar` | Cria um usuário (`email` e `senha`) |
| POST | `/auth/login` | Retorna `token` (JWT) e `refreshToken` |
| POST | `/auth/renovar` | Troca o par por um novo, mesmo com o JWT vencido |

### Contas

| Método | Rota | Descrição |
| --- | --- | --- |
| POST | `/Conta` | Cria uma conta para o usuário logado |
| GET | `/Conta?pagina=1&tamanhoPagina=20` | Lista as contas em ordem de número (todas, se `Admin`) |
| GET | `/Conta/{numero}` | Busca uma conta pelo número |
| PUT | `/Conta/{numero}` | Renomeia a conta |
| POST | `/Conta/{numero}/encerrar` | Encerra a conta (exige saldo zero) |
| DELETE | `/Conta/{numero}` | Exclui a conta, só se ela não tiver lançamentos |

### Lançamentos

| Método | Rota | Descrição |
| --- | --- | --- |
| POST | `/Lancamento` | Transferência entre contas |
| POST | `/Lancamento/deposito` | Depósito na conta |
| POST | `/Lancamento/saque` | Saque da conta |
| GET | `/Lancamento?pagina=1&tamanhoPagina=20` | Lista os lançamentos, do mais novo para o mais antigo (todos, se `Admin`) |
| GET | `/Lancamento/{id}` | Busca um lançamento pelo id |
| GET | `/Lancamento/transacao/{id}` | Busca o par de uma transação (`Admin`) |
| POST | `/Lancamento/correcao` | Estorna uma transferência (`Admin`) |

As listagens aceitam `pagina` (padrão `1`) e `tamanhoPagina` (padrão `20`, máximo `100`) e respondem com:

```json
{ "itens": [ ... ], "pagina": 1, "tamanhoPagina": 20, "totalItens": 3, "totalPaginas": 1 }
```

</details>

<details>
<summary><strong>Regras de negócio e validação</strong></summary>

Validação de entrada (`400` com `ValidationProblemDetails`):

| Campo | Regra |
| --- | --- |
| `nome` da conta | Obrigatório, até 250 caracteres |
| `email` | Obrigatório, formato válido, até 256 caracteres |
| `senha` | Obrigatória, até 100 caracteres. No cadastro, no mínimo 8 caracteres, com maiúscula, minúscula, número e símbolo |
| `token` / `refreshToken` | Obrigatórios, até 2000 e 100 caracteres |
| `cpf` | 11 dígitos, sem pontuação, com dígitos verificadores válidos |
| `valor` | Maior que zero, no máximo duas casas decimais |
| `numeroContaOrigem` / `numeroContaDestino` | Maiores que zero e diferentes entre si |
| `descricao` | Opcional, até 250 caracteres |
| `pagina` / `tamanhoPagina` | `pagina` maior que zero; `tamanhoPagina` entre 1 e 100 |

Regras de negócio:
- Saque e transferência exigem saldo suficiente, inclusive para `Admin`.
- Conta encerrada não envia nem recebe lançamentos, e não é reaberta.
- O encerramento exige saldo zero; a exclusão só é permitida para conta sem lançamentos.
- A conta Caixa não pode ser movimentada diretamente, renomeada, encerrada nem excluída.
- Depósito e saque não aceitam correção.
- As datas do lançamento são definidas pelo servidor, não pelo cliente.

</details>

<details>
<summary><strong>Respostas de erro</strong></summary>

Todas no formato `ProblemDetails` (RFC 7807):

| Status | Quando |
| --- | --- |
| `400` | Validação de entrada, saldo insuficiente, valor zero ou negativo, nome inválido, cadastro recusado (senha fraca ou e-mail em uso) |
| `401` / `403` | Token ausente, inválido ou vencido, ou login recusado / sem permissão |
| `404` | Conta ou lançamento não encontrado (inclui conta de outro usuário) |
| `409` | Conflito com o estado atual: conta encerrada, encerramento com saldo, exclusão de conta com lançamentos, operação na Caixa, correção de depósito ou saque, autenticação simultânea do mesmo usuário |
| `500` | Erro inesperado; o detalhe fica só no log |

</details>

<details>
<summary><strong>Logs</strong></summary>

- Uma linha por requisição (método, rota, status, tempo e id do usuário).
- Logs de negócio nas operações que movimentam dinheiro ou mudam a conta, com campos estruturados (`IdTransacao`, `Valor`, `NumeroConta`).
- Nunca são logados CPF, nome, e-mail, senha ou token; um teste confere a criação de conta.
- Em Development sai em texto, com o SQL do EF Core; nos outros ambientes sai em JSON, sem o SQL.

</details>

<details>
<summary><strong>Estrutura de pastas</strong></summary>

| Projeto | Responsabilidade |
| --- | --- |
| `Ledger.Domain` | Entidades (`Conta`, `Lancamento`), value objects (`Cpf`, `Valor`), exceções de domínio e interfaces dos repositórios |
| `Ledger.Application` | Casos de uso, DTOs, interface de autenticação, profiles do AutoMapper e validação de entrada |
| `Ledger.Infrastructure` | EF Core (`LedgerContext`, migrations), repositórios, Unit of Work, Identity, geração do JWT e seeds |
| `Ledger.Api` | Controllers, tratamento global de exceções, políticas, CORS, headers de segurança, Serilog, Swagger e configuração |
| `Ledger.Front` | Tela única em HTML e JavaScript que consome a API |

Na raiz ficam o `Dockerfile` da API, o `docker-compose.yml` (banco, API e front) e o `.env.example` com as variáveis que o Compose lê.

```
Ledger.Domain/
├── Entities/           # Conta (agregado) e Lancamento
├── ValueObjects/       # Cpf e Valor
├── Exceptions/         # exceções de regra de negócio
├── Enums/              # TipoOperacao
├── Constantes/         # dados da conta Caixa
└── Repositories/       # interfaces dos repositórios e do Unit of Work

Ledger.Application/
├── UseCases/           # uma classe por operação (Contas e Lancamentos)
├── Dtos/               # entrada e saída da API, incluindo a paginação
├── Profiles/           # mapeamentos do AutoMapper
├── Errors/             # erros tipados do FluentResults
├── Extensions/         # regra de acesso (dono da conta ou Admin)
├── Interfaces/         # IAutenticacaoService, implementada na Infrastructure
└── Validation/         # atributos de validação (CPF, duas casas decimais)

Ledger.Infrastructure/
├── Data/               # LedgerContext e seeds (role Admin e conta Caixa)
├── Repositories/       # repositórios e Unit of Work
├── Identity/           # usuário, cadastro e login, JWT e refresh token
└── Migrations/         # migrations do EF Core

Ledger.Api/
├── Autorizacao/        # nomes das políticas
├── Controllers/        # AuthController, ContaController e LancamentoController
├── Handlers/           # tratamento global de exceções
├── Extensions/         # usuário logado e registro de banco, autenticação, CORS, Swagger, casos de uso, seeds e headers
└── Program.cs          # monta a aplicação chamando as extensions

Ledger.Front/
├── index.html          # telas de login, contas e operações, com a CSP
├── app.js              # chamadas à API e renovação do token
└── estilo.css

Ledger.Tests/
├── Unitarios/          # domínio, casos de uso, validação e API, sem banco
└── Integracao/
    ├── BancoDeDados/   # repositórios contra PostgreSQL em container
    └── Api/            # endpoints por HTTP, incluindo concorrência
```

</details>
