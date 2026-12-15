# Proposal

## Why

O grupo precisa registrar quanto recebe, quanto paga todo mês e quanto pretende investir. Quando um valor muda, os meses anteriores precisam continuar calculados com o valor antigo.

## What Changes

- Categorias de despesa: lista inicial que o grupo pode criar, renomear, desativar e reativar.
- Receitas e custos fixos com histórico de valores por mês de início.
- Encerramento de receita ou custo fixo sem apagar o histórico.
- Percentual das receitas sugerido para investimentos, também com histórico.
- Tela de configuração reunindo esses itens.

## Capabilities

### New Capabilities

- `expense-categories`: categorias usadas para classificar despesas.
- `income`: receitas recorrentes e seu histórico.
- `fixed-expenses`: custos fixos e seu histórico.
- `investment-target`: percentual das receitas destinado a investimentos.

### Modified Capabilities

Nenhuma.

## Impact

Novas tabelas, migration, endpoints, tela e item de menu. Depende de `add-household-groups`.
