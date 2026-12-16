# Proposal

## Why

Lançar despesas variáveis uma a uma é trabalhoso. Faturas de cartão e extratos bancários já trazem esses gastos. Ler os arquivos e classificá-los com IA transforma o lançamento em uma revisão.

## What Changes

- Upload de arquivos PDF, CSV e OFX.
- OFX e CSV são lidos por parser determinístico e a IA só classifica. A IA lê o PDF por inteiro.
- A IA classifica cada gasto entre as categorias ativas do grupo, usando "Outros" quando não tiver certeza.
- Prévia obrigatória antes de salvar: o usuário edita descrição, valor, data e categoria e marca ou desmarca cada lançamento.
- Entradas que não são gasto (salário, estorno, pagamento da fatura) vêm desmarcadas.
- Duplicatas (data, valor e descrição normalizada já existentes no grupo) vêm marcadas como tais e desmarcadas.
- Os lançamentos confirmados viram despesas variáveis do mês, com origem "importada".
- O arquivo original não é guardado.
- Despesas importadas podem ser reclassificadas pela edição que já existe.

## Capabilities

### New Capabilities

- `statement-import`: leitura de faturas e extratos, classificação por IA, prévia e criação das despesas.

### Modified Capabilities

Nenhuma por ora. A despesa passa a registrar origem e chave de deduplicação, mas `variable-expenses` ainda não está em `openspec/specs` (a mudança `add-variable-expenses` não foi arquivada). Se for arquivada antes, a alteração entra como delta dessa capability.

## Impact

Nova coluna em `VariableExpense` (origem e chave de deduplicação), migration, parsers de OFX e CSV, serviço de importação, endpoints de análise (devolve a prévia) e de confirmação, tela de upload e prévia, indicador de despesa importada. Depende de `add-ai-settings`, do provedor, e de `add-variable-expenses`.

Fora do escopo: OCR de imagem, aprender com reclassificações, dividir parcelas e guardar o arquivo enviado.
