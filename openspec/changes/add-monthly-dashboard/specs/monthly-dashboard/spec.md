# Spec Delta

## Purpose

Mostra o resultado financeiro de um mês do grupo e a meta de investimento correspondente.

## ADDED Requirements

### Requirement: Totais do mês
O sistema SHALL mostrar o total de receitas, de custos fixos, de despesas variáveis e a sobra do mês escolhido.

#### Scenario: Cálculo
- **WHEN** o mês tem receitas de 10.000, custos fixos de 4.000 e despesas variáveis de 3.000
- **THEN** a sobra mostrada é 3.000

#### Scenario: Gastos acima das receitas
- **WHEN** os gastos superam as receitas
- **THEN** a sobra aparece negativa e destacada, não só pela cor

#### Scenario: Mês passado
- **WHEN** um valor mudou em um mês posterior ao consultado
- **THEN** o resumo usa os valores vigentes no mês consultado

### Requirement: Navegação por mês
O sistema SHALL abrir no mês atual e permitir consultar outros meses, passados ou futuros.

#### Scenario: Mês sem dados
- **WHEN** o mês não tem receitas nem gastos
- **THEN** os totais são zero e a tela informa que não há lançamentos

### Requirement: Gráfico por categoria
O sistema SHALL mostrar quanto cada categoria representa do total de gastos, somando custos fixos e despesas variáveis.

#### Scenario: Composição
- **WHEN** Moradia soma 3.500 em um total de gastos de 7.000
- **THEN** Moradia aparece com 50%

#### Scenario: Leitura sem o gráfico
- **WHEN** a pessoa não distingue as cores ou usa leitor de tela
- **THEN** encontra categoria, valor e percentual em texto

#### Scenario: Sem gastos
- **WHEN** o mês não tem gastos
- **THEN** o gráfico dá lugar a uma mensagem

### Requirement: Valor a investir
O sistema SHALL mostrar o percentual vigente e o valor correspondente, calculado sobre as receitas do mês.

#### Scenario: Cálculo
- **WHEN** as receitas são 10.000 e o percentual é 20
- **THEN** o valor a investir é 2.000

#### Scenario: Sobra insuficiente
- **WHEN** a sobra é menor que o valor a investir
- **THEN** a tela avisa e informa quanto falta

#### Scenario: Percentual não definido
- **WHEN** o mês não tem percentual vigente
- **THEN** a tela informa isso e leva à configuração
