# Tasks

## 1. Modelo de dados

- [x] 1.1 Adicionar `Source` e `ImportKey` a `VariableExpense`, com índice por grupo e chave, e a migration, e verificar que a migration se aplica e que as despesas existentes ficam como `Manual`
- [x] 1.2 Incluir a origem em `Expense` e na lista de despesas, garantir que a edição não altera origem nem chave e verificar por teste de `VariableExpenseService` e dos endpoints

## 2. Cliente de IA

- [x] 2.1 Estender `IAiClient` com documento opcional e esquema JSON de saída para Anthropic, OpenAI e Gemini, e verificar por testes com servidor HTTP falso que cada provedor recebe o PDF e o esquema no formato próprio e que a saída é lida
- [x] 2.2 Verificar por teste que respostas fora do esquema ou truncadas viram erro de provedor, sem expor o conteúdo

## 3. Leitores de arquivo

- [x] 3.1 Criar o leitor de OFX (SGML v1, XML v2, codificação, débito e crédito) e verificar por testes com arquivos de exemplo dos dois formatos
- [x] 3.2 Criar o leitor de CSV (separador, codificação, formatos de data e decimal, sinal do gasto) com a identificação das colunas pela IA a partir do cabeçalho e das primeiras linhas, e verificar por testes com CSVs de estilos diferentes e com mapeamento inválido
- [x] 3.3 Criar o leitor de PDF, que envia o arquivo ao provedor com o esquema de lançamentos, infere o ano pelo período e descarta linhas inválidas contando-as, e verificar por teste com respostas simuladas, inclusive data sem ano

## 4. Classificação, duplicatas e análise

- [x] 4.1 Criar a classificação em lotes de 100 descrições, só com descrições e categorias ativas, com "Outros" para id desconhecido, e verificar por teste que datas e valores não vão na requisição e que categoria inválida cai em "Outros"
- [x] 4.2 Criar a chave de deduplicação e a marcação de duplicados com a regra do n-ésimo lançamento, e verificar por testes de reenvio do mesmo arquivo, compras idênticas no mesmo dia e despesa editada depois
- [x] 4.3 Criar `POST /api/statement-imports/analyze` com validação de formato, tamanho e quantidade, exigência de IA configurada e códigos de erro no `ProblemDetails`, e verificar por teste todos os cenários de envio da spec e que nada é gravado em disco nem criado no banco
- [x] 4.4 Verificar por teste que logs de sucesso e de falha da análise não contêm conteúdo do arquivo, descrições nem valores

## 5. Confirmação

- [x] 5.1 Criar `POST /api/statement-imports` que valida o lote, recalcula a chave, grava as despesas com origem `Import` em uma transação e devolve a quantidade, e verificar por teste datas em meses diferentes, lote com item inválido recusado por inteiro, duplicado marcado salvo e isolamento entre grupos
- [x] 5.2 Verificar por teste que as despesas importadas entram no resumo mensal por categoria

## 6. Aplicação web

- [x] 6.1 Criar a tela de importação em `/expenses/import` (envio, estados de carregamento e de erro por código, aviso sobre o envio do PDF, orientação quando a IA não está configurada) e verificar por testes de componente
- [x] 6.2 Criar a prévia editável (marcar, desmarcar, editar data, descrição, valor e categoria, selo de ignorado ou duplicado com o motivo, contagem de omitidos, aviso de mais de um mês, confirmação bloqueada sem itens e durante o envio) e verificar por testes de componente
- [x] 6.3 Na tela de despesas, adicionar o botão "Importar", o selo "Importada" e a troca rápida de categoria na linha, e verificar por testes de componente

## 7. Documentação e integração

- [x] 7.1 Documentar no README os formatos aceitos, os limites e o que é enviado ao provedor de IA
- [ ] 7.2 No ambiente em container, com uma chave real, importar um OFX, um CSV e um PDF, conferir a prévia, confirmar, reenviar o mesmo arquivo e ver os duplicados, reclassificar uma despesa e conferir o resumo; verificar também que um PDF demorado não é cortado pelo proxy do container `web`
