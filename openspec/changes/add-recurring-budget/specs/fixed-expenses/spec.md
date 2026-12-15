# Spec Delta

## Purpose

Registra os custos fixos do grupo e preserva o valor que cada um tinha em cada mês.

## ADDED Requirements

### Requirement: Cadastro de custo fixo
O sistema SHALL permitir cadastrar vários custos fixos, cada um com nome, categoria ativa, valor maior que zero e mês de início.

#### Scenario: Novo custo fixo
- **WHEN** um membro informa nome, categoria e valor, sem mudar o mês sugerido
- **THEN** o custo vale a partir do mês atual

#### Scenario: Dados inválidos
- **WHEN** o nome está vazio, falta a categoria ou o valor não é maior que zero
- **THEN** o sistema recusa e indica o campo

### Requirement: Atualização de valor
O sistema SHALL permitir informar um novo valor escolhendo o mês a partir do qual ele vale, passado, atual ou futuro.

#### Scenario: Outro mês
- **WHEN** o mês escolhido ainda não tem valor registrado
- **THEN** uma nova versão é criada e as anteriores são mantidas

#### Scenario: Mesmo mês
- **WHEN** o mês escolhido já tem valor registrado
- **THEN** o novo valor substitui o daquele mês

### Requirement: Valor vigente
O sistema SHALL usar em cada mês a versão mais recente iniciada até aquele mês.

#### Scenario: Entre duas versões
- **WHEN** há valores desde janeiro e desde maio, e se consulta março
- **THEN** vale o valor de janeiro

#### Scenario: Antes do início
- **WHEN** se consulta um mês anterior à primeira versão
- **THEN** o custo não é considerado

### Requirement: Histórico
O sistema SHALL mostrar todas as versões de cada custo fixo, com mês de início e valor.

#### Scenario: Consulta
- **WHEN** um membro abre o histórico
- **THEN** vê as versões em ordem de mês

### Requirement: Encerramento
O sistema SHALL permitir encerrar um custo fixo a partir de um mês escolhido, preservando o histórico.

#### Scenario: Depois do encerramento
- **WHEN** se consulta o mês do encerramento ou um posterior
- **THEN** o custo não é considerado, e os meses anteriores continuam iguais

#### Scenario: Cadastro por engano
- **WHEN** o custo é encerrado no próprio mês de início
- **THEN** ele não é considerado em mês algum

#### Scenario: Atualizar encerrado
- **WHEN** um membro tenta informar novo valor para um custo encerrado
- **THEN** o sistema recusa

### Requirement: Categoria do custo fixo
O sistema SHALL permitir trocar a categoria de um custo fixo, valendo para todos os meses dele.

#### Scenario: Troca
- **WHEN** um membro troca a categoria
- **THEN** os meses anteriores passam a ser classificados na nova categoria
