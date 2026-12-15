# Financials

Aplicação de controle financeiro, com backend em .NET 10, arquitetura em camadas (DDD), Entity Framework Core, PostgreSQL e login próprio, e aplicação web em Angular 22 com Angular Material.

## Executar com Docker

1. Copie o modelo de variáveis:

```powershell
Copy-Item .env.example .env
```

2. Preencha em `.env`:
   - `POSTGRES_PASSWORD`: senha do banco (não use `;`).
   - `JWT_SIGNING_KEY`: chave aleatória com pelo menos 32 caracteres.

3. Suba o ambiente:

```powershell
docker compose up -d --build --wait
```

- Aplicação web: http://localhost:4200
- Swagger: http://localhost:8080/swagger
- Saúde: http://localhost:8080/health

Se a porta 4200, 8080 ou 5432 já estiver em uso na sua máquina (o NVIDIA Broadcast, por exemplo, usa a 8080), troque `WEB_PORT`, `API_PORT` ou `POSTGRES_PORT` no `.env`.

A aplicação web é servida por nginx, que repassa `/api` para a API. As duas ficam no mesmo endereço, sem CORS. Acesse por `localhost`: por IP em HTTP o navegador recusa o cookie de sessão.

### Criar o primeiro usuário

Não há tela de cadastro. Crie o usuário pela API:

1. Abra http://localhost:8080/swagger.
2. Em `POST /api/auth/register`, clique em **Try it out**.
3. Informe e-mail e senha no corpo e clique em **Execute**. A resposta `201` confirma a criação.
4. Entre com esses dados em http://localhost:4200.

A senha precisa de 6 caracteres ou mais, com maiúscula, minúscula, número e símbolo.

O compose é o ambiente de desenvolvimento: aplica as migrations ao iniciar e publica o Swagger. As portas ficam acessíveis só na própria máquina.

Para parar, `docker compose down`. Os dados e os logs ficam nos volumes; `docker compose down -v` apaga os dois.

## Desenvolver sem container para a API

Exige o .NET SDK 10. Suba só o banco e informe os segredos por variáveis de ambiente:

```powershell
docker compose up -d --wait postgres
```

```powershell
$env:ConnectionStrings__Database = "Host=localhost;Port=5432;Database=financials;Username=financials;Password=SUA_SENHA"
```

```powershell
$env:Jwt__SigningKey = "SUA_CHAVE_COM_PELO_MENOS_32_CARACTERES"
```

```powershell
dotnet run --project backend/src/Financials.Api
```

A API atende em http://localhost:5080. O arquivo `backend/src/Financials.Api/Financials.Api.http` tem exemplos de chamadas.

## Desenvolver a aplicação web

Exige Node 24.15 ou superior. Deixe a API atendendo em http://localhost:5080 (seção anterior) e rode:

```powershell
npm --prefix frontend ci
```

```powershell
npm --prefix frontend start
```

A aplicação abre em http://localhost:4200 e o `frontend/proxy.conf.json` encaminha `/api` para a API. Se o ambiente em container estiver no ar, pare o serviço `web` antes (`docker compose stop web`), pois os dois usam a porta 4200.

## Personalizar

### Cores

Todas as cores ficam em `frontend/src/styles/_brand.scss`. Altere `primary`, `secondary` e `tertiary` (destaque) nos mapas `$light` (tema claro) e `$dark` (tema escuro), junto com o respectivo `on-*`, que é a cor do texto sobre elas. Os tons derivados são calculados a partir desses valores. Mantenha o contraste entre cada cor e seu `on-*` em 4,5:1 ou mais.

Depois recompile (`docker compose up -d --build --wait`; com `npm start` a tela atualiza sozinha).

### Item de menu

1. Crie o componente em `frontend/src/app/features`.
2. Adicione a rota em `frontend/src/app/app.routes.ts`, dentro dos `children` da rota protegida, com `path` e `title`.
3. Adicione o item em `frontend/src/app/layout/navigation.ts`, com `label`, `path` e `icon` (de `@fortawesome/free-solid-svg-icons`).

### Nome da aplicação

Altere `frontend/src/app/app-info.ts` e o `<title>` de `frontend/src/index.html`.

## Testes

```powershell
dotnet test backend/Financials.slnx
```

```powershell
npm --prefix frontend test -- --watch=false
```

## Migrations

```powershell
dotnet ef migrations add NomeDaMigration -p backend/src/Financials.Infrastructure -s backend/src/Financials.Api -o Persistence/Migrations
```

O comando exige as duas variáveis de ambiente acima. Apague os comentários dos arquivos gerados, pois o projeto não usa comentários no código.

Fora do desenvolvimento as migrations não são aplicadas na inicialização (`Database:ApplyMigrationsOnStartup`).

## Autenticação

| Endpoint | Uso |
|---|---|
| `POST /api/auth/register` | Cria a conta |
| `POST /api/auth/login` | Devolve o access token e grava o cookie de refresh |
| `POST /api/auth/refresh` | Usa o cookie para emitir um novo par; sem corpo |
| `POST /api/auth/logout` | Revoga o refresh token e apaga o cookie (exige access token); sem corpo |

`login` e `refresh` respondem `accessToken` e `accessTokenExpiresAt`. O refresh token vai somente no cookie `refresh_token` (`HttpOnly`, `SameSite=Strict`, `Secure`, `Path=/api/auth`), fora do alcance de scripts.

A senha precisa de 6 caracteres ou mais, com maiúscula, minúscula, número e símbolo. Cinco senhas erradas bloqueiam a conta por 15 minutos.

| Configuração | Padrão |
|---|---|
| `Jwt:Issuer` e `Jwt:Audience` | `Financials` |
| `Jwt:AccessTokenMinutes` | 15 |
| `Jwt:RefreshTokenDays` | 7 |
| `Auth:RefreshCookie:Secure` | `true` |

O Safari não grava cookie `Secure` em `http://localhost`. Para usá-lo em desenvolvimento, defina `Auth__RefreshCookie__Secure=false` na API.

## Logs

Os logs são JSON estruturado. Cada destino é ligado em `appsettings.json` ou por variável de ambiente.

| Destino | Configuração | Padrão | No compose |
|---|---|---|---|
| Console | `Logs:Console:Enabled` | ligado | |
| Arquivo | `Logs:File:Enabled`, `Logs:File:Path` | ligado | volume `api-logs` |
| PostgreSQL | `Logs:Database:Enabled`, `Logs:Database:TableName` | desligado | `LOGS_DATABASE_ENABLED` |
| Seq | `Logs:Seq:Enabled`, `Logs:Seq:Url` | desligado | `LOGS_SEQ_ENABLED`, `LOGS_SEQ_URL` |

Outros destinos entram adicionando o pacote do Serilog e a seção `Serilog:WriteTo`. O compose não inclui um servidor Seq.

## Estrutura

```
backend/src/Financials.Domain          regras de negócio, BasicEntity
backend/src/Financials.Application     contratos dos casos de uso
backend/src/Financials.Infrastructure  EF Core, Identity, auditoria, tokens
backend/src/Financials.Api             endpoints, erros, logs, OpenAPI
backend/tests/Financials.UnitTests     testes unitários
frontend/src/app/core                   sessão, guards, interceptor e tema
frontend/src/app/layout                 barra superior e menu lateral
frontend/src/app/features               telas
frontend/src/styles                     cores e tema
```

Entidades novas herdam de `BasicEntity` e passam a ser auditadas sem código extra.
