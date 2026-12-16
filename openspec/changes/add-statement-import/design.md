# Design

## Context

Ver `proposal.md`. Depende de `add-ai-settings`, que entrega `IAiClient` para três provedores em texto, e de `add-variable-expenses`: `VariableExpenseService` já valida categoria ativa e `VariableExpense` não tem origem. O resumo mensal soma `VariableExpense`, então despesas importadas entram nele sem mudança.

## Goals / Non-Goals

**Goals:** transformar um arquivo em despesas revisadas com pouco esforço, sem criar lançamento errado sem o usuário ver, e expondo o mínimo de dados ao provedor.

**Non-Goals:** vários arquivos em um envio, OCR de imagem, aprender com reclassificações, dividir parcelas, guardar o arquivo, conciliar fatura com extrato, importar receitas.

## Decisions

- **Duas chamadas sem estado no servidor.** `POST /api/statement-imports/analyze` (multipart) devolve a prévia e `POST /api/statement-imports` recebe os lançamentos revisados e cria as despesas. A prévia vive só no navegador, sem tabela temporária nem arquivo no servidor, o que atende à privacidade e dispensa limpeza.
- **O arquivo é lido em memória e descartado,** com limite de 10 MB e de 1.000 lançamentos por arquivo.
- **Três leitores atrás de uma interface.**
  - OFX: parser próprio, tolerante ao formato SGML da versão 1 e a `ISO-8859-1`. Débito (valor negativo) é gasto, crédito não.
  - CSV: detecção de separador, codificação e formato numérico (`1.234,56` e `1,234.56`). A IA recebe só cabeçalho e as primeiras linhas e devolve o mapeamento das colunas e qual sinal indica gasto; o resto é lido sem IA. O usuário vê o resultado na prévia, então um mapeamento errado é visível.
  - PDF: enviado inteiro ao provedor com um esquema JSON de lançamentos, o único caminho em que a IA lê o conteúdo.
- **Classificação em lotes de até 100 descrições.** A IA recebe só as descrições e a lista de categorias ativas com seus ids, e devolve para cada uma `categoryId` e `isExpense` com um motivo curto. Datas e valores não são enviados nesse passo. Um id desconhecido vira "Outros", localizada pelo nome normalizado; se o grupo a renomeou ou desativou, usa a primeira categoria ativa em ordem alfabética.
- **No PDF, a IA já devolve categoria e se é gasto** na mesma chamada, para evitar uma segunda ida ao provedor com o mesmo conteúdo.
- **Extensão de `IAiClient`:** entrada opcional de documento (bytes e tipo) e esquema JSON de saída, mapeados para o recurso equivalente de cada provedor. A saída é validada por código, nunca confiada: lançamento sem data ou valor válidos é descartado e contado como omitido.
- **Valor sempre positivo** na despesa. O sinal serve só para decidir se é gasto.
- **Chave de deduplicação** em `VariableExpense.ImportKey` (nulo para as lançadas à mão): hash de data, valor e descrição normalizada (minúsculas, sem acento, espaços colapsados). Ela é gravada na criação e **não muda** quando a despesa é editada, o que mantém a detecção depois de uma correção.
- **Compras idênticas:** na prévia, o n-ésimo lançamento de um arquivo com a mesma chave é duplicado se já existirem n ou mais despesas com essa chave. Assim, dois cafés iguais no mesmo dia continuam importáveis, mas reenviar o arquivo marca ambos.
- **`ExpenseSource` (`Manual`, `Import`)** em `VariableExpense`, padrão `Manual` na migration. `Expense` e a lista passam a trazer a origem, e a tela mostra um selo "Importada".
- **O servidor recalcula a chave e revalida tudo na confirmação.** Dados do cliente nunca são confiáveis. Uma entrada inválida recusa o lote inteiro, que é gravado em uma só transação.
- **Data na prévia é a do lançamento,** não a do vencimento da fatura. Compras de um mês podem aparecer na fatura de outro, e cada despesa conta no mês da sua data. A tela de prévia avisa quando o arquivo cobre mais de um mês.
- **Reclassificação pela edição que já existe** (`PUT /api/variable-expenses/{id}`), que não altera origem nem chave. A tela de despesas ganha troca rápida de categoria na própria linha.
- **Entrada na tela de despesas,** com botão "Importar" e rota `/expenses/import`, sem novo item de menu. Sem IA configurada, a tela leva para a configuração.
- **Erros previsíveis com código no `ProblemDetails`** (`ai-not-configured`, `unsupported-file`, `file-too-large`, `unreadable-file`, `provider-error`) para a tela mostrar a orientação certa.
- **Nada do conteúdo vai para logs:** só tipo, tamanho, contagens, duração e provedor.

## Risks / Trade-offs

- [A IA erra a categoria ou o valor de um PDF] → a prévia é obrigatória e editável.
- [PDF grande ou lento estoura o tempo da requisição] → tempo limite longo no provedor e na tela, com estado de carregamento, e limite de 10 MB; conferir o limite do proxy do container `web`.
- [Custo por análise cai na chave do grupo] → o tamanho do arquivo e o número de lançamentos têm teto.
- [CSV de um banco que o mapeamento não entende] → a prévia mostra o resultado e o usuário pode desistir; sem prévia utilizável, a mensagem pede outro arquivo.
- [Duas importações iguais confirmadas ao mesmo tempo] → sem proteção no servidor nesta versão; o botão fica desabilitado durante o envio.
- [Descrições de compra são dados pessoais enviados a um provedor externo] → só descrições, sem valores nem datas, no CSV e no OFX; o PDF é enviado inteiro, o que a tela de envio informa.
- [Hash cobre só o mesmo texto de descrição] → a mesma compra com descrição diferente entre fatura e extrato não é detectada; fora do escopo.

## Migration Plan

Uma migration adiciona `Source` (padrão `Manual`) e `ImportKey` (nula, indexada com o grupo) a `VariableExpense`. Registros existentes ficam como lançados à mão, e não há retrocompatibilidade a manter na API além dos campos novos na resposta.
