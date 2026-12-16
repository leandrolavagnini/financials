# Design

## Context

Ver `proposal.md`.

## Goals / Non-Goals

**Goals:** parcelas já contadas nos meses seguintes.

**Non-Goals:** parcelar uma despesa já lançada, editar todas as parcelas de uma vez, reconhecer parcelas na importação de fatura.

## Decisions

- **Uma despesa por parcela,** ligadas por `InstallmentGroupId`. Lista e resumo mensal passam a contá-las sem mudança.
- **Valor informado é o total,** dividido em centavos; a sobra vai para a primeira parcela.
- **Mesma data nos meses seguintes,** ajustada ao último dia quando o mês é mais curto.
- **De 2 a 48 parcelas.**

## Risks / Trade-offs

- [Fatura importada repetir uma parcela lançada à mão] → o usuário desmarca na prévia.
