# Design

## Context

Ver `proposal.md`. O isolamento por grupo vem de `add-household-groups`; a auditoria existente guarda só quem alterou e quando, não o valor anterior.

## Goals / Non-Goals

**Goals:** cálculo de qualquer mês reproduzível, com a regra de vigência em um só lugar.

**Non-Goals:** parcelamentos, periodicidade diferente de mensal, outras moedas, exclusão definitiva, reabrir item encerrado.

## Decisions

- **Item separado das versões.** `RecurringItem` (tipo receita ou custo fixo, nome, categoria, mês de encerramento) e `RecurringAmount` (mês, valor), único por item e mês. Um só modelo atende aos dois tipos. Datas de início e fim em cada registro exigiriam manter intervalos sem sobreposição.
- **Valor vigente = maior mês de início menor ou igual ao consultado,** como função do domínio, testável sem banco e reutilizada pelo resumo.
- **Mês gravado como `date` no dia 1.**
- **Valores em `numeric(14,2)` e `decimal`;** nunca ponto flutuante.
- **Mesmo mês atualiza a linha existente;** a auditoria registra quem alterou.
- **Percentual em tabela própria** (`InvestmentRate`), com a mesma regra.
- **Categoria no item, não na versão.** Guardá-la por versão complicaria a tela para um caso raro.
- **Categorias iniciais criadas junto com o grupo;** a migration preenche os grupos existentes.
- **Uma tela "Orçamento"** com abas para receitas, custos fixos, investimentos e categorias.

## Risks / Trade-offs

- [Trocar a categoria ou o nome altera a leitura de meses passados] → comportamento documentado nas specs.
- [Lançamento retroativo vale só até a versão seguinte] → o histórico mostra os meses de início.
- [Encerrar antes de versões já registradas] → elas permanecem no histórico e não entram nos cálculos.
