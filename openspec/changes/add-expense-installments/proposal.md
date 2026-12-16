# Proposal

## Why

Compras parceladas pesam em vários meses, e hoje cada parcela precisa ser lançada à mão.

## What Changes

- No lançamento de despesa variável, opção "Compra parcelada" com o número de parcelas.
- O valor informado é o total; cada parcela é contada em um mês.
- Exclusão de uma parcela ou da compra inteira.

## Capabilities

### New Capabilities

Nenhuma.

### Modified Capabilities

- `variable-expenses`: lançamento parcelado.

## Impact

Três colunas novas em `VariableExpenses` (migration), endpoints de lançar e excluir e tela de despesas. Depende de `add-variable-expenses`.
