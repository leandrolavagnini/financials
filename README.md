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

- Aplicação web: http://localhost:4201
- Swagger: http://localhost:8081/swagger
- Saúde: http://localhost:8081/health

Se a porta 4201, 8081 ou 5433 já estiver em uso na sua máquina, troque `WEB_PORT`, `API_PORT` ou `POSTGRES_PORT` no `.env`.

A aplicação web é servida por nginx, que repassa `/api` para a API. As duas ficam no mesmo endereço, sem CORS. Acesse por `localhost`: por IP em HTTP o navegador recusa o cookie de sessão.

### Criar o primeiro usuário

Na aplicação web, use **Criar conta** na tela de login. Se preferir, crie pela API:

1. Abra http://localhost:8081/swagger.
2. Em `POST /api/auth/register`, clique em **Try it out**.
3. Informe e-mail e senha no corpo e clique em **Execute**. A resposta `201` confirma a criação.
4. Entre com esses dados em http://localhost:4201.

A senha precisa de 6 caracteres ou mais, com maiúscula, minúscula, número e símbolo.

O compose é o ambiente de desenvolvimento: aplica as migrations ao iniciar e publica o Swagger. As portas ficam acessíveis só na própria máquina.

Para parar, `docker compose down`. Os dados e os logs ficam nos volumes; `docker compose down -v` apaga os dois.

## Publicar na VPS

O workflow `.github/workflows/ci-cd.yml` roda os testes em cada pull request para `main` e, a cada push em `main`, entra na VPS por SSH, faz `git pull` e sobe o `docker-compose.prod.yml`. Na VPS só a porta `8081` é publicada, para conviver com o ClinicPlan, que usa a 80 e a 443.

### Preparar a VPS (uma vez)

1. Dê à VPS acesso de leitura ao repositório. O GitHub não aceita a mesma deploy key em dois repositórios, então gere uma só para este:

```bash
ssh-keygen -t ed25519 -f ~/.ssh/financials_deploy -N ""
cat >> ~/.ssh/config <<'FIM'
Host github-financials
  HostName github.com
  User git
  IdentityFile ~/.ssh/financials_deploy
  IdentitiesOnly yes
FIM
cat ~/.ssh/financials_deploy.pub
```

Cadastre a chave pública em **Settings → Deploy keys** do repositório. Se o repositório for público, clone por HTTPS e pule este passo.

2. Clone e preencha o `.env`:

```bash
git clone git@github-financials:leandrolavagnini/financials.git
cd financials
cp .env.example .env
openssl rand -hex 32
openssl rand -base64 48
```

Use o primeiro valor em `POSTGRES_PASSWORD` e o segundo em `JWT_SIGNING_KEY`.

3. Libere a porta 8081 no firewall da VPS e no painel da Hostinger, se houver um firewall ativo lá.

4. Suba e crie o primeiro usuário (a produção não publica o Swagger):

```bash
docker compose -f docker-compose.prod.yml up -d --build --wait
curl -X POST http://localhost:8081/api/auth/register -H 'Content-Type: application/json' -d '{"email":"voce@exemplo.com","password":"TroqueEsta1!"}'
```

A aplicação fica em `http://<IP da VPS>:8081`.

### Secrets do GitHub

Em **Settings → Secrets and variables → Actions**:

| Secret | Valor |
|---|---|
| `VPS_HOST` | IP da VPS |
| `VPS_USER` | usuário SSH |
| `VPS_SSH_KEY` | chave privada usada pelo GitHub Actions para entrar na VPS |
| `VPS_DEPLOY_PATH` | caminho completo da pasta clonada |

`VPS_HOST`, `VPS_USER` e `VPS_SSH_KEY` podem ter os mesmos valores do ClinicPlan.

### Segurança enquanto não houver domínio

- O acesso é por HTTP: senhas, tokens, faturas enviadas e chaves de IA trafegam sem criptografia.
- Por isso o cookie de sessão vai sem `Secure` (`AUTH_COOKIE_SECURE=false`). Ao colocar HTTPS na frente, mude para `true`.
- `POST /api/auth/register` é aberto: quem alcançar a porta pode criar uma conta.

## Desenvolver sem container para a API

Exige o .NET SDK 10. Suba só o banco e informe os segredos por variáveis de ambiente:

```powershell
docker compose up -d --wait postgres
```

```powershell
$env:ConnectionStrings__Database = "Host=localhost;Port=5433;Database=financials;Username=financials;Password=SUA_SENHA"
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

A aplicação abre em http://localhost:4201 e o `frontend/proxy.conf.json` encaminha `/api` para a API. Se o ambiente em container estiver no ar, pare o serviço `web` antes (`docker compose stop web`), pois os dois usam a porta 4201.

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

## Inteligência artificial

As funções de IA usam a chave de API do próprio grupo, informada na tela **IA** do menu. Há uma configuração por grupo, compartilhada por todos os membros, e qualquer membro pode alterá-la ou removê-la.

1. Abra **IA**, escolha o provedor (Anthropic, OpenAI ou Google Gemini) e confirme o modelo. A tela sugere um modelo para cada provedor, e você pode trocá-lo.
2. Cole a chave de API e use **Testar**, que faz uma chamada mínima ao provedor sem salvar nada.
3. Use **Salvar**. Ao editar depois, deixe a chave em branco para mantê-la.

A chave é cifrada com o Data Protection do ASP.NET Core antes de ir para o banco e nunca volta pela API: a tela mostra só os quatro últimos caracteres. Ela também não é escrita em logs nem em mensagens de erro.

Arquivos e textos enviados para análise de IA saem do aplicativo e vão ao provedor escolhido, que os trata conforme as regras dele.

### Chaves de cifragem

O texto cifrado fica no banco e o anel de chaves que o decifra fica **fora** do banco, em `DataProtection:KeysPath`. No compose, é o volume `api-keys`, montado em `/app/keys`. Em desenvolvimento sem container, defina `DataProtection__KeysPath` com uma pasta sua; sem isso, o ASP.NET usa uma pasta padrão do usuário que pode não ser duradoura.

Se o volume `api-keys` for apagado (`docker compose down -v` apaga todos), as chaves de API salvas deixam de poder ser lidas. A tela passa a mostrar a IA como não configurada, e basta informar a chave de novo. Os demais dados não são afetados. Faça cópia do volume junto com a do banco se quiser evitar isso.

| Configuração | Padrão |
|---|---|
| `AiProviders:Anthropic:DefaultModel` | `claude-sonnet-5-5` |
| `AiProviders:OpenAi:DefaultModel` | `gpt-5-mini` |
| `AiProviders:Gemini:DefaultModel` | `gemini-2.5-flash` |
| `AiProviders:<provedor>:BaseUrl` | endereço público do provedor |
| `AiProviders:TestTimeoutSeconds` | 15 |

Os nomes de modelo mudam com o tempo. Confira a documentação do provedor e ajuste o padrão se um deles deixar de existir.

## Compras parceladas

Em **Despesas**, marque **Compra parcelada** e informe o número de parcelas (2 a 48). O valor é o **total** da compra: ele é dividido em uma despesa por mês, a partir da data informada, com os centavos que sobram na primeira. Cada parcela pode ser editada sozinha, e a exclusão pode ser de uma parcela ou de todas.

A importação de fatura não reconhece parcelas lançadas à mão; desmarque-as na prévia para não duplicar.

## Importar faturas e extratos

Em **Despesas**, o botão **Importar fatura ou extrato** lê um arquivo de fatura de cartão ou de extrato bancário, identifica os gastos e sugere a categoria de cada um. Exige a IA configurada (seção anterior).

1. Escolha um arquivo e use **Analisar**.
2. Revise a prévia: edite data, descrição, valor e categoria, e marque ou desmarque cada lançamento. Nada é salvo antes de **Salvar**.
3. Cada lançamento marcado vira uma despesa variável, no mês da sua data, com o selo **Importada**. A categoria pode ser trocada depois na própria linha da lista de despesas.

| Formato | Como é lido |
|---|---|
| OFX | Pelo próprio arquivo, sem IA. Valores negativos são gastos e positivos são entradas. A IA só classifica. |
| CSV | A IA identifica as colunas a partir do cabeçalho e das primeiras linhas, e o restante é lido por código. A IA só classifica. |
| PDF | O arquivo inteiro vai ao provedor, que extrai e classifica os lançamentos. Aceita faturas digitalizadas, mas não PDFs protegidos por senha. |

Limites: um arquivo por vez, até 10 MB e 1.000 lançamentos.

- **Entradas que não são gasto** (salário, estorno, transferência recebida e pagamento da fatura do cartão) vêm desmarcadas, com o motivo. Marque-as se quiser incluí-las.
- **Duplicadas** são lançamentos que já foram importados antes (mesma data, valor e descrição). Vêm desmarcadas, e continuam assim mesmo se a despesa foi editada depois. Duas compras idênticas no mesmo dia continuam importáveis.
- **Mês de cada despesa:** vale a data do lançamento, não o vencimento da fatura. A prévia avisa quando o arquivo cobre mais de um mês.

### Privacidade

O arquivo não é guardado e seu conteúdo não vai para os logs, que registram só formato, tamanho, contagens e tempo. O que é enviado ao provedor de IA escolhido:

- **PDF:** o arquivo inteiro, com todos os dados da fatura.
- **CSV e OFX:** só a descrição de cada gasto, sem data nem valor, para classificar. No CSV, vão também o cabeçalho e as primeiras linhas, para identificar as colunas.

O nginx do container `web` aceita envios de até 12 MB e espera até 330 s pela resposta da API, para análises demoradas de PDF.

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
