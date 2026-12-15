# Proposal

## Why

O grupo precisa ver, em cada mês, quanto entrou, quanto saiu, quanto sobrou e quanto deveria investir.

## What Changes

- Tela de resumo com receitas, custos fixos, despesas variáveis e sobra.
- Gráfico com o percentual de cada categoria no total de gastos.
- Valor a investir, calculado sobre as receitas, com aviso quando a sobra não basta.
- Navegação entre meses.

## Capabilities

### New Capabilities

- `monthly-dashboard`: visão consolidada de um mês do grupo.

### Modified Capabilities

Nenhuma.

## Impact

Endpoint de resumo, tela, item de menu e uma biblioteca de gráficos. Depende de `add-recurring-budget` e `add-variable-expenses`.
