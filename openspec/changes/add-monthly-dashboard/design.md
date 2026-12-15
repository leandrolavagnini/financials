# Design

## Context

Ver `proposal.md`. Todos os dados já existem; o resumo só lê e calcula.

## Goals / Non-Goals

**Goals:** um único cálculo, no servidor, coerente com as telas de lançamento.

**Non-Goals:** comparação entre meses, exportação, orçamento por categoria, registro do valor efetivamente investido, saldo acumulado.

## Decisions

- **Endpoint único por mês,** que devolve totais, categorias e meta. Somar no navegador duplicaria a regra de vigência.
- **Nada é materializado.** O volume de uma família permite calcular a cada consulta, e correções retroativas aparecem de imediato.
- **Arredondamento para centavos, com metade para longe do zero.**
- **Chart.js usado diretamente em um componente próprio,** em formato de rosca. Um adaptador para Angular adicionaria uma dependência que precisa acompanhar as versões do framework.
- **Seguir a skill `dataviz`** para cores e legenda.

## Risks / Trade-offs

- [Percentuais arredondados podem não somar 100] → aceito; os valores em reais são exatos.
- [Meses futuros parecem realizados] → a tela indica que é uma projeção.
