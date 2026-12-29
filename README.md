# 🚀 NoteesApp API - Backend

API RESTful para gerenciamento de notas com organização por pastas e tags, desenvolvida com .NET 10, Entity Framework Core e PostgreSQL (ou SQL Server, ou Oracle).

[![CI](https://github.com/PedroBeltraoDev/NoteesApp-BE/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/PedroBeltraoDev/NoteesApp-BE/actions/workflows/ci.yml)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)

## 🌍 Projeto no ar

| O quê | Endereço |
|-------|----------|
| **Front Blazor** (neste repositório) | https://noteesapp-blazor.vercel.app |
| **Front Vue** ([NoteesApp-UI](https://github.com/PedroBeltraoDev/NoteesApp-UI)) | https://noteesapp-ui.vercel.app |
| **API** (verificação de saúde) | https://noteesapp-api.vercel.app/api/health |

Os dois fronts usam a mesma API e o mesmo banco. Para testar sem criar conta, abra o front Blazor e clique em
**Experimentar sem cadastro**: a conta já vem com notas de exemplo e dura 30 minutos.

O primeiro acesso pode demorar alguns segundos: a API e o banco hibernam quando ficam sem uso.

## 📋 Índice

- [Projeto no ar](#-projeto-no-ar)
- [Funcionalidades](#-funcionalidades)
- [Tecnologias](#-tecnologias)
- [Arquitetura](#-arquitetura)
- [Como Rodar Localmente](#-como-rodar-localmente)
- [Front Blazor](#-front-blazor)
- [PostgreSQL, SQL Server ou Oracle](#-postgresql-sql-server-ou-oracle)
- [Testes](#-testes)
- [Deploy](#-deploy)
- [Segurança](#-segurança)

---

## ✨ Funcionalidades

- ✅ **Autenticação própria com JWT**: cadastro, login, refresh token com rotação, logout e exclusão da conta (com confirmação de senha)
- ✅ **Notas por usuário**: cada pessoa só enxerga e altera as próprias notas
- ✅ **CRUD Completo** de notas (Criar, Ler, Atualizar, Deletar)
- ✅ **Organização por Pastas** e Tags
- ✅ **Notas Fixadas** (pin/unpin)
- ✅ **Busca e Filtros** por pasta e tag
- ✅ **Validações** de conteúdo (título 3-200 chars, conteúdo 10-1000 chars)
- ✅ **Paginação opcional** (`page`/`pageSize`) e ordenação (fixadas primeiro, depois mais recentes)
- ✅ **Swagger/OpenAPI** para documentação
- ✅ **Health checks**: liveness (`/api/health`) e readiness com banco (`/api/health/ready`)
- ✅ **Logs estruturados** com ILogger
- ✅ **Tratamento de Erros** global com middleware
- ✅ **Relatório por pasta e tag**, com stored procedure no SQL Server (T-SQL) e no Oracle (PL/SQL)
- ✅ **Três bancos**: PostgreSQL (padrão e produção), SQL Server ou Oracle, por configuração
- ✅ **Testes** unitários e de integração, com PostgreSQL, SQL Server e Oracle reais no GitHub Actions

---

## 🛠 Tecnologias

| Categoria | Tecnologia |
|-----------|------------|
| **Framework** | .NET 10 |
| **Linguagem** | C# 14 |
| **ORM** | Entity Framework Core 10 |
| **Banco de Dados** | PostgreSQL (Neon) em produção; SQL Server 2022 ou Oracle 23ai opcionais |
| **Front** | Blazor WebAssembly (`NotesApp.Blazor`) |
| **Testes** | xUnit, Moq, bUnit, Testcontainers, coverlet |
| **CI** | GitHub Actions |
| **Documentação** | Swagger/OpenAPI |
| **Mapeamento** | Manual (extension methods em `Mappers/NoteMapper.cs`) |
| **Deploy** | Vercel (API em contêiner, front Blazor em arquivos estáticos) |
| **Monitoramento** | Health Checks |

---

## 🏗 Arquitetura

```
┌─────────────────────────────────────────────────────────────┐
│                    NoteesApp API                            │
├─────────────────────────────────────────────────────────────┤
│                                                             │
│  ┌─────────────┐   ┌─────────────┐   ┌─────────────────┐    │
│  │ Controllers │ → │  Services   │ → │   Repositories  │    │
│  │  (HTTP)     │   │ (Business)  │   │   (Data Access) │    │
│  └─────────────┘   └─────────────┘   └────────┬────────┘    │
│                                               │             │
│                                        ┌──────▼──────┐      │
│                                        │ PostgreSQL  │      │
│                                        │   (Neon)    │      │
│                                        └─────────────┘      │
│                                                             │
└─────────────────────────────────────────────────────────────┘
```

### Camadas

| Camada | Responsabilidade |
|--------|-----------------|
| **Controllers** | Receber requisições HTTP, validar ModelState, retornar respostas padronizadas |
| **Services** | Regras de negócio, validações, logging, orquestração |
| **Repositories** | Acesso ao banco de dados, queries EF Core |
| **Mappers** | Conversão entre DTOs e entidade (`NoteMapper`) |
| **Models** | Entidades do domínio (Note) |
| **DTOs** | Objetos de transferência de dados (CreateNoteDto, UpdateNoteDto, etc.) |

---

## 🚀 Como Rodar Localmente

### Pré-requisitos

- .NET 10 SDK
- PostgreSQL (local ou Neon)
- Git

### Passos

```bash
# 1. Clonar repositório
git clone https://github.com/PedroBeltraoDev/NoteesApp-BE.git
cd NoteesApp-BE

# 2. Copiar arquivo de exemplo
cp appsettings.json.example appsettings.json

# 3. Configurar connection string no appsettings.json
# Editar: ConnectionStrings:DefaultConnection

# 4. Instalar dependências
dotnet restore NotesApp.sln

# 5. Aplicar migrações (há um contexto por banco: informe o do PostgreSQL)
dotnet ef database update --context AppDbContext

# 6. Rodar a API
dotnet run

# 7. Acessar Swagger
http://localhost:5216/swagger
```

> **Migration `AddColumnLimitsAndNoteIndexes`**: limita `Folder` a 100 e `Content` a 1000 caracteres
> (`varchar`) e cria índices para a listagem. Antes de alterar as colunas ela confere se existe nota acima
> desses limites; se existir, **aborta com uma mensagem** (nada é truncado) e você precisa ajustar esses
> registros antes de aplicar a migration de novo. Em produção o banco não é migrado
> automaticamente: aplique a migration como passo do deploy.

### Variáveis de Ambiente

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=seu-host.neon.tech;Database=seu-db;Username=seu-user;Password=sua-senha;SSL Mode=Require"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "Jwt": {
    "Key": "uma-chave-aleatoria-com-no-minimo-32-caracteres",
    "AccessTokenMinutes": 15,
    "RefreshTokenDays": 14
  },
  "AllowedHosts": "*"
}
```

> **`Jwt:Key` é obrigatória**: sem ela (ou com menos de 32 caracteres) a API **não sobe**. Gere uma com
> `openssl rand -base64 48` (ou `python -c "import secrets; print(secrets.token_urlsafe(48))"`).
> Em produção ela vem da variável `Jwt__Key`, nunca do repositório.

> **Migration `AddUsersAndNoteOwnership` apaga as notas existentes.** As notas antigas não têm dono,
> então a migration executa `DELETE FROM "Notes"` antes de criar `Notes.UserId` (NOT NULL). Não há como
> desfazer. Aplique primeiro em uma *branch* do Neon (ou faça backup) se houver algo a preservar.

---

## 🖥 Front Blazor

`NotesApp.Blazor` é um front em Blazor WebAssembly que consome esta API: login, cadastro, recuperação de senha, conta demo, notas (criar,
editar, fixar, excluir), pastas, tags e paginação. Convive com o front em Vue; a API é a mesma.

**No ar:** https://noteesapp-blazor.vercel.app

```bash
# Terminal 1: API na porta 5216, aceitando a origem do front (sem PORT ela sobe na 8080)
PORT=5216 Cors__AllowedOrigins__0=http://localhost:5290 dotnet run --project NotesApp.Api.csproj

# Terminal 2: front em http://localhost:5290
dotnet run --project NotesApp.Blazor
```

No PowerShell, defina antes com `$env:PORT = "5216"` e `$env:Cors__AllowedOrigins__0 = "http://localhost:5290"`.

- **Endereço da API:** `ApiBaseUrl` em `NotesApp.Blazor/wwwroot/appsettings.json` (desenvolvimento) e
  `appsettings.Production.json` (versão publicada). Esses arquivos vão para o navegador: nunca coloque segredo neles.
- **Publicar:** veja [Front Blazor (Vercel)](#front-blazor-vercel). Localmente, `dotnet publish NotesApp.Blazor -c Release`
  gera arquivos estáticos; a versão publicada já aponta para a API de produção.

| Decisão | Motivo |
|---------|--------|
| WebAssembly, e não Blazor Server | A API REST já existe e a hospedagem é serverless; Server exigiria uma conexão WebSocket aberta por usuário |
| CSS próprio, sem biblioteca de componentes | São poucas telas, e a identidade é a do front Vue (cores, logo, cor por pasta). Evita baixar e sobrescrever um tema inteiro |
| Um só botão "Editar" que cobre o cartão | Clicar em qualquer ponto abre a nota, sem duplicar controles para teclado e leitor de tela |
| Modelos copiados, sem referenciar a API | Referenciar o projeto levaria ASP.NET Core e EF para o navegador. Os testes de contrato acusam divergências |
| Token num `DelegatingHandler` | As telas não sabem que existe JWT: ele é anexado, renovado num `401` e a chamada é repetida uma vez |
| Uma renovação por vez, inclusive entre abas | O refresh token é de uso único e o reuso derruba todas as sessões: semáforo na aba e Web Locks entre abas |
| Tokens no `localStorage` | Mantém o login ao recarregar. O risco é XSS: o Razor escapa todo o conteúdo e o app não usa `MarkupString`. A alternativa mais forte seria cookie `HttpOnly`, que muda a API |
| Serviços singleton | Cada aba é um processo de um usuário só, e o `IHttpClientFactory` cria handlers em outro escopo: com Scoped, o handler veria uma sessão vazia |

---

## 🗄 PostgreSQL, SQL Server ou Oracle

A API roda nos três bancos. `Database:Provider` escolhe: `Postgres` (padrão, o de produção), `SqlServer` ou `Oracle`. Um
valor desconhecido impede a partida.

```bash
# SQL Server local e descartável (troque a senha)
docker run -d --name noteesapp-mssql -p 1433:1433 -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD='<senha-forte>' mcr.microsoft.com/mssql/server:2022-latest

export Database__Provider=SqlServer
export ConnectionStrings__DefaultConnection='Server=localhost,1433;Database=noteesapp;User Id=sa;Password=<senha-forte>;TrustServerCertificate=True'
dotnet ef database update --context SqlServerAppDbContext
dotnet run --project NotesApp.Api.csproj
```

```bash
# Oracle local e descartável (troque as senhas). Usa a imagem da comunidade, que já traz o banco criado
docker run -d --name noteesapp-oracle -p 1521:1521 -e ORACLE_PASSWORD='<senha>' -e APP_USER=noteesapp -e APP_USER_PASSWORD='<senha>' gvenzl/oracle-free:23-slim

export Database__Provider=Oracle
export ConnectionStrings__DefaultConnection='User Id=noteesapp;Password=<senha>;Data Source=localhost:1521/FREEPDB1'
dotnet ef database update --context OracleAppDbContext
dotnet run --project NotesApp.Api.csproj
```

> O Oracle precisa ser o **23ai ou mais novo**: as colunas `bool` são `BOOLEAN`, tipo que o 19c e o 21c não têm.

Mudou o modelo? Gere **uma migration para cada banco**; um teste falha se faltar alguma:

```bash
dotnet ef migrations add NomeDaMudanca --context AppDbContext
Database__Provider=SqlServer dotnet ef migrations add NomeDaMudanca --context SqlServerAppDbContext -o Migrations/SqlServer
Database__Provider=Oracle dotnet ef migrations add NomeDaMudanca --context OracleAppDbContext -o Migrations/Oracle
```

### O que muda entre os bancos

| Ponto | PostgreSQL | SQL Server | Oracle |
|-------|------------|------------|--------|
| Contexto e migrations | `AppDbContext`, `Migrations/` | `SqlServerAppDbContext`, `Migrations/SqlServer/` | `OracleAppDbContext`, `Migrations/Oracle/` |
| Excluir a pasta | `ON DELETE SET NULL` | `NO ACTION`: o banco recusa dois caminhos de cascata até `Notes` (erro 1785), e o EF solta as notas | `ON DELETE SET NULL` |
| Excluir a conta | Cascata | Apaga as notas e depois a conta, na mesma transação | Cascata |
| Nome único da pasta | Índice em `lower("Name")` | Collation `Latin1_General_100_CI_AS` na coluna | Índice em `LOWER("Name")` |
| Tags | `text[]` e `unnest` | JSON em `nvarchar(max)` e `OPENJSON` | JSON em `CLOB` e `JSON_TABLE` |
| Consulta por tag | LINQ | LINQ | SQL em `OracleNoteRepository`: o provider não traduz LINQ sobre a lista |
| Nota sem conteúdo | `''` | `''` | Texto vazio **é** `NULL`: a coluna aceita nulo, e a leitura devolve `""` |
| Índice das demos | `WHERE "IsDemo"` | `WHERE [IsDemo] = 1` | Sem filtro: linhas com `NULL` já ficam fora do índice |
| Índice do link de senha | Aceita vários `NULL` | Aceita um só: o índice é filtrado com `IS NOT NULL` | Aceita vários `NULL` |
| Datas | `timestamptz` | `datetime2` sem fuso: um conversor marca como UTC na leitura | `TIMESTAMP` sem fuso: o mesmo conversor |
| Relatório | LINQ (não exige migration em produção) | Procedure `dbo.usp_NotesByFolderAndTag` | Procedure `SP_NOTES_BY_FOLDER_TAG` |

> **Imagem Docker com SQL Server:** as imagens rodam sem ICU (`DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`) para iniciar
> mais rápido, e o driver do SQL Server não abre conexão nesse modo. Rode com `-e DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0`.

### A mesma procedure em T-SQL e PL/SQL

As duas estão nas migrations `AddNotesReportProcedure` e passam pelos mesmos testes.

| T-SQL (SQL Server) | PL/SQL (Oracle) |
|--------------------|-----------------|
| `CREATE OR ALTER PROCEDURE` | `CREATE OR REPLACE PROCEDURE` |
| `@UserId uniqueidentifier` | `p_user_id IN RAW` |
| O `SELECT` da procedure já devolve as linhas | Devolve por um parâmetro `OUT SYS_REFCURSOR`, com `OPEN p_result FOR SELECT ...` |
| Chamada com `SqlQuery` do EF | Chamada com `OracleCommand`, que lê o cursor |
| `OPENJSON(n.Tags) WITH (...)` | `JSON_TABLE(n."Tags", '$[*]' COLUMNS (tag VARCHAR2(4000) PATH '$'))` |
| `TRIM(x) <> N''` | `TRIM(x) IS NOT NULL`: no Oracle, texto vazio é `NULL` |
| `CASE WHEN x IS NULL THEN 1 ELSE 0 END` para pôr os nulos no fim | `NULLS LAST` |

---

## 🧪 Testes

### Rodar Testes

```bash
# Todos os testes (a raiz tem a solution e o projeto da API, então informe a solution)
dotnet test NotesApp.sln

# Com detalhes
dotnet test NotesApp.sln --verbosity normal

# Com code coverage
dotnet test NotesApp.sln --collect:"XPlat Code Coverage"

# Sem Docker: só os testes que não precisam de banco
dotnet test NotesApp.sln --filter "FullyQualifiedName!~IntegrationTests.SqlServerTests&FullyQualifiedName!~IntegrationTests.OracleTests&FullyQualifiedName!~IntegrationTests.PostgresTests"

# Apenas NoteServiceTests
dotnet test NotesApp.sln --filter "FullyQualifiedName~NoteServiceTests"
```

### Estrutura de Testes

Os testes da API ficam em `NotesApp.Api.Tests`:

```
NotesApp.Api.Tests/
├── NoteServiceTests.cs                 # regras de negócio e isolamento entre usuários (repositório mockado)
├── AuthServiceTests.cs                 # registro, login, refresh (rotação/reuso) e logout (repositório mockado)
├── TokenServiceTests.cs                # JWT (claims, expiração, algoritmo) e hash do refresh token
├── NoteMapperTests.cs                  # mapeamento DTO <-> entidade
├── ExceptionHandlingMiddlewareTests.cs # tradução de exceções em HTTP
├── NoteRepositoryQueryTests.cs         # SQL gerado para o Npgsql (filtro por dono, tags, paginação)
├── ApiIntegrationTests.cs              # API real: 401 sem/ com token inválido, paginação, health
├── PasswordResetTests.cs               # "esqueci a senha": prazo, uso único, intervalo, falha no envio e fluxo pela API
├── AuthFlowTests.cs                    # API real + banco em memória: fluxo de auth e isolamento de notas
├── SwaggerTests.cs                     # todo endpoint tem descrição no Swagger
└── TestHosts.cs                        # fábricas de host de teste
```

Os do front ficam em `NotesApp.Blazor.Tests`:

```
NotesApp.Blazor.Tests/
├── TokenRefreshTests.cs   # renovação do token: chamadas paralelas, duas abas, recusa e falha passageira
├── ServiceTests.cs        # cliente HTTP, sessão, logout e proteção contra open redirect
├── FormModelTests.cs      # validação dos formulários
├── ComponentTests.cs      # telas de login, senha e notas (bUnit)
├── ApiContractTests.cs    # o cliente Blazor contra a API real em memória
└── TestDoubles.cs         # servidor e storage de mentira
```

Os de integração ficam em `NotesApp.IntegrationTests` e **precisam do Docker ligado**. O Testcontainers cria um PostgreSQL,
um SQL Server e um Oracle descartáveis, um de cada vez, aplica as migrations de verdade e roda **os mesmos casos nos três**:
tags, paginação, pastas, exclusão em cascata, datas, link de senha de uso único e relatório. Com os dados em memória, o
Oracle ocupa uns 5 GB: reserve 8 GB para o Docker. Nenhum deles usa a string de conexão configurada na máquina.

O workflow `.github/workflows/ci.yml` roda tudo em cada PR e na `main`, com um job por banco.

---

### Endpoints

Todas as rotas de `/api/notes`, `/api/folders`, `/api/reports`, `/api/auth/me` e `/api/auth/delete-account` exigem o header `Authorization: Bearer <accessToken>`.

| Método | Endpoint | Auth | Descrição |
|--------|----------|------|-----------|
| `POST` | `/api/auth/register` | não | Cria a conta e já devolve os tokens (`201`; `409` se o e-mail já existe) |
| `POST` | `/api/auth/demo` | não | Cria uma **conta demo** temporária (sem corpo, e-mail ou senha) e já devolve os tokens (`201`; `503` se há demos demais ativas) |
| `POST` | `/api/auth/login` | não | Devolve os tokens (`401` para e-mail/senha inválidos) |
| `POST` | `/api/auth/refresh` | não | Troca o refresh token por um novo par de tokens |
| `POST` | `/api/auth/logout` | não | Revoga o refresh token informado |
| `POST` | `/api/auth/forgot-password` | não | Envia por e-mail o link para redefinir a senha. Corpo `{ "email" }`. A resposta é a mesma, exista a conta ou não; `503` se o envio não está configurado |
| `POST` | `/api/auth/reset-password` | não | Troca a senha. Corpo `{ "token", "password" }`. Link inválido, usado ou vencido: `400` com `errors.code = "invalid_reset_token"` |
| `GET` | `/api/auth/me` | sim | Dados do usuário autenticado |
| `POST` | `/api/auth/delete-account` | sim | **Exclui a conta** com as notas, pastas e sessões (definitivo). Corpo `{ "password" }` com a senha atual; a conta demo pode mandar o corpo vazio. Senha errada: `400` com `errors.code = "invalid_password"` (não é `401`, para o cliente não achar que a sessão caiu) |
| `GET` | `/api/health` | não | Liveness: o processo está de pé (não acessa o banco) |
| `GET` | `/api/health/ready` | não | Readiness: verifica o banco; responde `503` se estiver inacessível |
| `GET` | `/api/notes` | sim | Listar notas (filtros opcionais: `?folderId=3&tag=Y`, ou `?folder=Nome` para clientes antigos; paginação opcional: `?page=1&pageSize=20`) |
| `GET` | `/api/notes/{id}` | sim | Buscar nota por ID |
| `POST` | `/api/notes` | sim | Criar nova nota |
| `PUT` | `/api/notes/{id}` | sim | Atualizar nota (o `id` vem só da rota; não enviar no body) |
| `DELETE` | `/api/notes/{id}` | sim | Excluir nota |
| `GET` | `/api/notes/folders` | sim | Nomes das pastas do usuário, inclusive as vazias (para clientes antigos; prefira `/api/folders`) |
| `GET` | `/api/notes/tags` | sim | Listar tags únicas (só do usuário) |
| `GET` | `/api/reports/notes-by-folder-tag` | sim | Relatório: notas por pasta e tag `{ folderId, folderName, tag, noteCount, pinnedCount, lastActivityAt }`. Período opcional: `?from=2026-01-01&to=2026-01-31` (dias em UTC, os dois incluídos). Uma nota com duas tags aparece em duas linhas |
| `GET` | `/api/folders` | sim | Pastas do usuário (inclusive as vazias) com o total de notas de cada uma: `{ id, name, noteCount, createdAt }` |
| `GET` | `/api/folders/{id}` | sim | Uma pasta (`404` se não existir ou for de outro usuário) |
| `POST` | `/api/folders` | sim | Criar pasta `{ "name": "Trabalho" }` (`201`; `409` se já existe uma com esse nome; `400` se vazio ou com mais de 100 caracteres) |
| `PUT` | `/api/folders/{id}` | sim | Renomear (`409` se o nome é de outra pasta; trocar só maiúsculas/minúsculas é permitido) |
| `DELETE` | `/api/folders/{id}` | sim | Excluir a pasta. **As notas dela não são apagadas**: ficam sem pasta |

Fixar/desafixar uma nota é feito alterando `isPinned` no `PUT`.

### Autenticação

Fluxo para o frontend:

1. `POST /api/auth/register` ou `POST /api/auth/login` com `{ "email", "password" }` (senha de 8 a 128 caracteres).
   A resposta traz `data` com:
   ```json
   {
     "accessToken": "eyJ...",              // JWT, vale 15 min; vai em Authorization: Bearer
     "accessTokenExpiresAt": "2026-10-20T12:15:00Z",
     "refreshToken": "…",                  // opaco, vale 14 dias, uso único
     "refreshTokenExpiresAt": "2026-11-03T12:00:00Z",
     "user": { "id": "…", "email": "pessoa@exemplo.com" }
   }
   ```
2. Envie `Authorization: Bearer <accessToken>` em toda chamada a `/api/notes/*`.
3. Ao receber `401` (mensagem `Token expirado`), chame `POST /api/auth/refresh` com `{ "refreshToken" }`.
   A resposta é um **novo par de tokens**: guarde o novo `refreshToken`, o anterior deixa de valer.
4. Se o refresh também falhar com `401`, a sessão acabou: volte para a tela de login.
5. No logout, chame `POST /api/auth/logout` com `{ "refreshToken" }` e apague os tokens locais.
6. Para excluir a conta, chame `POST /api/auth/delete-account` com `{ "password" }` e depois apague os tokens locais (os
   refresh tokens já foram apagados no servidor junto com a conta).

Regras importantes:

- **Dono das notas**: vem sempre do token. Qualquer `userId` enviado no corpo é ignorado. Nota de outro usuário
  responde `404` (não `403`), como se não existisse.
- **Reuso de refresh token**: apresentar de novo um refresh token já usado é tratado como roubo e **revoga todas
  as sessões** do usuário. Por isso o frontend deve evitar dois refreshes simultâneos com o mesmo token
  (ex.: duas abas): serialize a renovação.
- **Senhas** são guardadas com PBKDF2 (`PasswordHasher` do ASP.NET Core); refresh tokens ficam no banco só como hash SHA-256.
- **Limite de tentativas**: `register`, `login`, `refresh`, `logout`, `forgot-password` e `reset-password` aceitam 10 requisições por minuto por IP
  (`RateLimiting:AuthPermitLimit`); acima disso a resposta é `429`.
- **Erros** seguem o formato `{ "success": false, "message": "…", "errors": { campo: [mensagens] } }`.

### Recuperação de senha

1. `forgot-password` grava o **hash** de um token aleatório de 256 bits e envia o link `PasswordReset:Url#token=…`.
2. O front lê o token e o envia com a senha nova para `reset-password`.

- O link vale 30 minutos (`PasswordReset:Minutes`), funciona **uma vez** e é cancelado por um pedido mais novo. Abrir a
  página não o consome: antivírus e leitores de e-mail costumam visitar links antes da pessoa.
- Trocar a senha **revoga todos os refresh tokens** da conta. Um access token já emitido ainda vale até vencer (15 min).
- Há um intervalo de 60 s entre dois e-mails para a mesma conta (`PasswordReset:CooldownSeconds`), além do limite por IP.
- O token vai depois do `#`: o navegador não envia essa parte, então ela não aparece em logs nem no `Referer`.
- **Limitação:** o texto da resposta não revela se a conta existe, mas o tempo pode (só há envio quando existe). O
  cadastro já responde `409` para e-mail em uso, então isso não expõe nada novo.

Em Development sem `Email:Host`, o e-mail é escrito no log da API. Para ver o e-mail de verdade, use um servidor local:

```bash
docker run -d -p 1025:1025 -p 8025:8025 axllent/mailpit   # caixa de entrada em http://localhost:8025
# Email__Host=localhost Email__Port=1025 Email__Security=None
```

> **Migration `AddPasswordReset`**: só acrescenta duas colunas opcionais e um índice em `Users`; não mexe em dados.
> Aplique no banco **antes** de publicar esta API (a API nova lê essas colunas).

### Paginação

- Sem `page` nem `pageSize`, `GET /api/notes` devolve **todas** as notas (comportamento anterior).
- Com qualquer um dos dois, devolve só a página pedida e preenche `pagination` na resposta
  (`page` ≥ 1, `pageSize` de 1 a 100, padrão 20). Valores fora desses limites retornam `400`.
- A ordem é estável entre páginas: fixadas primeiro, depois mais recentes, com o `id` como desempate.
- O filtro por `tag` ignora maiúsculas/minúsculas e `GET /api/notes/tags` agrupa tags que só diferem por isso.

```json
{
  "success": true,
  "data": [ /* notas da página */ ],
  "pagination": { "page": 2, "pageSize": 5, "totalItems": 11, "totalPages": 3 }
}
```

> Use `/api/health` para pings frequentes (ex.: manter o Render acordado). `/api/health/ready`
> abre conexão com o banco e, num Neon em *scale-to-zero*, acorda o banco a cada chamada.

### Pastas

Uma pasta é uma entidade do usuário (`Folders`): existe mesmo vazia, pode ser renomeada e excluída. Uma nota está em
**no máximo uma** pasta (`folderId`, `null` = sem pasta); as tags continuam sendo vários rótulos por nota.

- O nome é único **por usuário, sem diferenciar maiúsculas/minúsculas** ("Trabalho" = "trabalho"): índice único em
  `(UserId, lower(Name))`. Nomes são aparados e espaços repetidos viram um só.
- Nas notas, a pasta é indicada por **`folderId`** (a resposta traz `folderId` e `folder`, o nome). Se o `folderId` não
  for de uma pasta do usuário, a resposta é `404` ("Pasta não encontrada") e a nota não é salva.
- **Compatibilidade com o front antigo:** enviar só `folder` (o nome) ainda funciona: usa a pasta de mesmo nome ou a cria.
  Se vierem os dois, vale o `folderId`. O filtro `?folder=Nome` continua aceito (ignora maiúsculas/minúsculas).
- Excluir uma pasta não apaga notas: o banco as deixa sem pasta (`ON DELETE SET NULL`).

> **Migration `AddFolders`**: troca o texto `Notes.Folder` por `Notes.FolderId` + a tabela `Folders`, **preservando os
> dados**: cada nome de pasta vira uma pasta do dono (variações de maiúsculas e espaços nas pontas viram uma só) e as
> notas passam a apontar para ela. O `Down` devolve o nome para dentro das notas (pastas vazias se perdem).
> Testada num Postgres real (branch do Neon com cópia dos dados): conversão, índice único e `Down`. Em produção,
> aplique pela sua máquina como as anteriores e **antes de publicar esta versão da API** (a API nova não funciona com a coluna antiga).

### Conta demo

`POST /api/auth/demo` cria uma conta de demonstração para experimentar o app sem cadastro. Ela funciona como uma conta
normal (notas, pastas, tags) e já vem com 3 notas de exemplo, mas **dura 30 minutos** (`Demo:Minutes`, de 1 a 240).
O prazo é imposto **no servidor**, não só na tela:

- O **access token** da demo nunca vale além do prazo, e o **refresh token** também vence com ela (renovar a sessão não
  alonga a demo). `UserDto` traz `isDemo` e `demoExpiresAt` (UTC); `GET /api/auth/me` também.
- Depois do prazo, `POST /api/auth/refresh` responde `401` com `errors.code = "demo_expired"` e a conta é apagada.
- **Limpeza:** como a hospedagem é serverless (sem tarefa agendada), as demos vencidas são apagadas **ao criar outra demo**
  e ao tentar renovar uma vencida. Apagar a conta leva junto notas, pastas e tokens (chaves estrangeiras em cascata).
  Contas reais nunca são tocadas (a limpeza só olha `IsDemo`).
- **Sem senha:** o login com o e-mail de uma demo é sempre recusado, e o domínio `demo.noteesapp.invalid` (reservado) não
  pode ser usado em cadastros.
- **Abuso:** a rota usa o limite por IP das rotas de `/api/auth` e há um teto de demos ao mesmo tempo
  (`Demo:MaxActive`, padrão 100; acima disso `503`).

> **Migration `AddDemoAccounts`**: só acrescenta `IsDemo` (padrão `false`), `DemoExpiresAt` e um índice parcial em `Users`;
> não mexe em dados. Aplique no banco **antes** de publicar esta API (a API nova lê essas colunas).

### Regras de uma nota

| Campo | Regra |
|-------|-------|
| `title` | Obrigatório, até 200 caracteres (sem tamanho mínimo) |
| `content` | Opcional (`""` é válido, o campo precisa vir), até 1000 caracteres |
| `folderId` | Opcional: id de uma pasta do usuário (`null` = sem pasta) |
| `folder` | Opcional, só por compatibilidade: nome da pasta (até 100 caracteres), usada ou criada se não vier `folderId` |
| `tags` | Até 20 tags de até 50 caracteres; vazias e repetidas são descartadas |

### Exemplo de Request/Response

**POST /api/notes**
```json
// Request
{
  "title": "Minha Nota",
  "content": "Conteúdo da nota",
  "folder": "Trabalho",
  "tags": ["importante", "urgente"],
  "isPinned": true
}

// Response (201 Created)
{
  "success": true,
  "message": "Nota criada com sucesso",
  "data": {
    "id": 1,
    "title": "Minha Nota",
    "content": "Conteúdo da nota...",
    "folder": "Trabalho",
    "tags": ["importante", "urgente"],
    "isPinned": true,
    "createdAt": "2024-01-15T10:30:00Z",
    "updatedAt": "2024-01-15T10:30:00Z"
  }
}
```

---

## 🌐 Deploy

### Backend (Vercel)

A Vercel não tem runtime .NET nativo: a API roda como **Function com imagem de contêiner**. A Vercel detecta o
`Dockerfile.vercel` na raiz (mesmo build do `Dockerfile`: imagens `dotnet/sdk:10.0` e `dotnet/aspnet:10.0`) e roteia o
tráfego para o contêiner, que escuta na porta da variável `PORT`. O `.dockerignore` mantém testes, `bin/obj` e arquivos
de configuração local fora da imagem.

1. Crie o projeto na Vercel ligado a este repositório, com o preset **Container**.
2. Em **Settings > Deployment Protection**, desative a *Vercel Authentication* (a API é pública; quem protege as rotas é o JWT).
3. Defina as variáveis da tabela abaixo (Settings > Environment Variables) e faça um *redeploy*: variáveis novas só valem
   para deploys novos.
4. Aplique as migrations no banco (veja abaixo) e confira `GET /api/health/ready` (200 = banco acessível).

O `Dockerfile` original continua válido para rodar localmente (`docker build .`) ou em outros provedores. Mantenha o
`Dockerfile` e o `Dockerfile.vercel` em sincronia.

> Funções na Vercel são sem estado e escalam a zero: a primeira requisição depois de um tempo parado pode demorar
> (partida a frio do .NET). `/api/health` não acessa o banco e é a melhor rota para checagens simples.

### Front Blazor (Vercel)

É um segundo projeto na Vercel, ligado a este mesmo repositório. A publicação gera só arquivos estáticos: não há servidor
.NET rodando, quem executa o C# é o navegador (WebAssembly).

1. Crie o projeto com **Root Directory** `NotesApp.Blazor` e preset **Other**. O `vercel.json` da pasta define o resto.
2. No projeto **da API**, inclua o endereço do front em `Cors__AllowedOrigins__1` (mantenha o `__0`) e faça um *redeploy*.

| No `vercel.json` | Motivo |
|------------------|--------|
| `buildCommand` chama `vercel-build.sh` | A imagem de build da Vercel não traz o .NET: o script instala o SDK e publica |
| `rewrites` para `index.html`, menos `_framework`, `css` e `js` | Recarregar `/login` precisa abrir o app. Já um arquivo que falta deve dar `404`, e não receber HTML no lugar |
| Cache de um ano em `_framework` | O nome de cada arquivo tem um hash do conteúdo: se o conteúdo muda, o nome muda |
| `ignoreCommand` | Não gera um deploy do front quando só a API mudou |

Os *previews* de PR abrem, mas não fazem login: a origem deles não está no CORS da API, e isso é proposital, porque eles
apontam para a API de produção.

### Variáveis de Ambiente (Vercel)

| Variável | Valor |
|----------|-------|
| `ConnectionStrings__DefaultConnection` | (string do Neon; marque como *sensitive*) |
| `Jwt__Key` | **Obrigatória.** Chave aleatória de no mínimo 32 caracteres (*sensitive*). A API não sobe sem ela. Trocá-la derruba todas as sessões |
| `Cors__AllowedOrigins__0`, `__1`… | URL de cada front, sem barra no fim (ex.: `https://noteesapp-ui.vercel.app`). Sem isso, só `http://localhost:5173` é aceito |
| `PasswordReset__Url` | Página do front que recebe o link (ex.: `https://meu-front/reset-password`). Sem ela, `forgot-password` responde `503` |
| `Email__Host`, `Email__Port` | Servidor SMTP do provedor de e-mail (porta padrão 587, com STARTTLS obrigatório) |
| `Email__Username`, `Email__Password` | Credenciais do SMTP (*sensitive*) |
| `Email__From` | Remetente, de um domínio verificado no provedor |
| `Database__Provider` | Não defina: o padrão já é `Postgres` |
| `ENABLE_SWAGGER` | true (opcional; Swagger só fica ativo em Development ou com esta variável) |

`ASPNETCORE_ENVIRONMENT` já vem como `Production` na imagem.

### Migrations em produção

O contêiner não tem terminal, então aplique as migrations da sua máquina, apontando para o banco de produção:

```bash
ConnectionStrings__DefaultConnection="<string do Neon>" dotnet ef database update --context AppDbContext
```

(no PowerShell: `$env:ConnectionStrings__DefaultConnection="<string do Neon>"; dotnet ef database update --context AppDbContext`).
Lembre que `AddUsersAndNoteOwnership` **apaga as notas existentes**. Teste antes numa *branch* do Neon.

### Banco de Dados (Neon)

- **Região:** AWS eu-west-2 (London)
- **Tipo:** PostgreSQL Serverless
- **Conexão:** SSL obrigatório

---

## 🔒 Segurança

### Medidas Implementadas

| Medida | Descrição |
|--------|-----------|
| **Autenticação** | JWT HS256 de curta duração (15 min), validando emissor, audiência, assinatura e expiração; refresh token com rotação e detecção de reuso |
| **Senhas** | PBKDF2 via `PasswordHasher`; mensagem única para e-mail/senha inválidos e verificação de hash também para e-mail inexistente (sem diferença de tempo) |
| **Isolamento** | Toda consulta filtra por `UserId` vindo do token; nota alheia responde `404` |
| **Rate limit** | Endpoints de `/api/auth` limitados por IP (429), usando o IP real via `X-Forwarded-For` do Render |
| **.gitignore** | appsettings.json, bin/, obj/ ignorados |
| **Variáveis de Ambiente** | Credenciais no Render, não no código |
| **CORS** | Apenas origens listadas em `Cors:AllowedOrigins` (padrão: localhost:5173) |
| **HTTPS** | Terminado pelo Render em produção; o redirecionamento da aplicação só roda em Development |
| **Validações** | DataAnnotations + validação manual no Service |
| **SQL Injection** | Previno com EF Core (parameterized queries) |

### Arquivos Sensíveis

```
✅ .gitignore configurado
✅ appsettings.json.example (sem credenciais)
✅ Variáveis no Render Dashboard
✅ Connection string rotacionada periodicamente
```

---

---

## 🤝 Contribuindo

1. Fork o projeto
2. Crie uma branch (`git checkout -b feature/AmazingFeature`)
3. Commit suas mudanças (`git commit -m 'Add AmazingFeature'`)
4. Push para a branch (`git push origin feature/AmazingFeature`)
5. Abra um Pull Request

---

## 👨‍💻 Autor

**Pedro Beltrão**

- GitHub: [@PedroBeltraoDev](https://github.com/PedroBeltraoDev)
- LinkedIn: [pedro-beltrao](https://www.linkedin.com/in/pedro-beltr%C3%A3o123/)
- Email: pedrobeltraodev@gmail.com

---

<div align="center">

**Feito por Pedro Beltrão**

[⬆ Voltar ao topo](#-noteesapp-api---backend)

</div>
