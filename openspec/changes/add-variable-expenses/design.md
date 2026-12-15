# Design

## Context

Ver `proposal.md`. Categorias e isolamento por grupo vêm das mudanças anteriores.

## Goals / Non-Goals

**Goals:** lançamento rápido, já que é a tarefa mais frequente.

**Non-Goals:** parcelamento, recorrência, importação de extrato, anexos, lixeira.

## Decisions

- **`VariableExpense` com data (`date`); o mês é derivado dela.** Guardar o mês à parte poderia divergir.
- **Índice por grupo e data** para a consulta mensal.
- **Exclusão definitiva com confirmação.** O histórico exigido vale para receitas e custos fixos; um lançamento errado não precisa ser preservado.
- **Formulário na própria tela da lista,** com a data de hoje sugerida.

## Risks / Trade-offs

- [Exclusão sem volta] → confirmação na tela.
- [Dois membros editando a mesma despesa] → vale a última gravação.
