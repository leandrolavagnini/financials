# Design

## Context

Ver `proposal.md`. O isolamento por grupo vem de `IGroupOwned` com filtro global e preenchimento do `GroupId` pelo interceptor. O `AuditingInterceptor` grava só data e usuário, nunca valores de colunas, então a chave não vaza por ele. Não há papéis nem armazenamento de segredos. O container `api` só tem volume para logs.

## Goals / Non-Goals

**Goals:** o grupo configura e testa o provedor sozinho, a chave nunca sai do backend, e a importação encontra um cliente pronto para os três provedores.

**Non-Goals:** papéis de administrador, chave por usuário, limite de custo, vários provedores ativos ao mesmo tempo, envio de documentos aos provedores (fica em `add-statement-import`).

## Decisions

- **Entidade `AiSettings` com `IGroupOwned` e índice único em `GroupId`.** Uma linha por grupo, sem histórico. Guarda provedor, modelo e a chave cifrada.
- **Cifragem com ASP.NET Core Data Protection** e um `purpose` próprio. Evita guardar uma chave mestra na configuração. O texto cifrado fica na coluna e o anel de chaves **fora do banco**, em um volume novo do container `api`. No mesmo banco, quem vazasse o banco levaria chave e anel juntos.
- **Chave ilegível vale como "não configurada".** Se o anel se perder, o grupo informa a chave de novo, em vez de a API falhar com erro.
- **A API nunca devolve a chave.** A resposta traz provedor, modelo, `configured` e os quatro últimos caracteres, guardados à parte no momento de salvar para não decifrar a cada consulta.
- **`PUT` sem chave mantém a existente,** para permitir trocar só o modelo.
- **Teste por `POST` separado, com valores do corpo.** Se a chave vier vazia, usa a salva. Não grava nada.
- **Interface `IAiClient` com uma implementação por provedor, resolvida pelo provedor da configuração.** Nesta mudança ela aceita instrução e texto e devolve texto, o bastante para o teste. `add-statement-import` a estende com documento e esquema JSON.
- **Chamadas por `HttpClient` e REST, sem SDKs.** São três APIs simples, e SDKs adicionariam três dependências a manter e a fixar em `Directory.Packages.props`. O custo é mapear à mão os erros de cada provedor.
- **Modelos sugeridos ficam em configuração (`AiProviders:<provedor>:DefaultModel`),** não no código, porque os nomes mudam. Os valores iniciais são confirmados na implementação, junto às documentações dos provedores.
- **Erros do provedor viram categorias** (chave recusada, modelo desconhecido, limite excedido, indisponível) e o corpo da resposta externa não é repassado nem registrado.
- **Tempo limite de 15 s no teste.**
- **Qualquer membro pode alterar ou remover,** coerente com `household-groups`, em que todos têm os mesmos direitos.
- **Tela "IA" em item de menu próprio,** com provedor, modelo, campo de chave, Testar, Salvar e Remover. O campo de chave começa vazio e mostra "termina em ...abcd" quando já existe.

## Risks / Trade-offs

- [Perda do volume das chaves de cifragem torna todas as chaves de API ilegíveis] → tratado como "não configurada", sem perda de outros dados; documentar o volume no README.
- [Qualquer membro pode ver a configuração e trocar a chave de todos] → aceito, como em `household-groups`.
- [Os parâmetros de cada API dos provedores mudam] → ficam isolados em uma classe por provedor, com testes que usam um servidor HTTP falso.
- [Gasto na chave do grupo por qualquer membro] → sem limite nesta versão; registrado como fora do escopo.
- [Teste consome tokens] → chamada mínima, com poucos tokens de saída.

## Migration Plan

Nova tabela por migration, sem dados a migrar. Em ambientes existentes, o volume do anel de chaves é criado no primeiro `docker compose up`.
