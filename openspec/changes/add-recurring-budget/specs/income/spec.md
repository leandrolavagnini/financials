# Spec Delta

## Purpose

Registra as receitas recorrentes do grupo e preserva o valor que cada uma tinha em cada mês.

## ADDED Requirements

### Requirement: Cadastro de receita
O sistema SHALL permitir cadastrar várias receitas, cada uma com nome, valor maior que zero e mês de início.

#### Scenario: Nova receita
- **WHEN** um membro informa nome e valor, sem mudar o mês sugerido
- **THEN** a receita vale a partir do mês atual

#### Scenario: Dados inválidos
- **WHEN** o nome está vazio ou o valor não é maior que zero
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
- **THEN** a receita não é considerada

### Requirement: Histórico
O sistema SHALL mostrar todas as versões de cada receita, com mês de início e valor.

#### Scenario: Consulta
- **WHEN** um membro abre o histórico
- **THEN** vê as versões em ordem de mês

### Requirement: Encerramento
O sistema SHALL permitir encerrar uma receita a partir de um mês escolhido, preservando o histórico.

#### Scenario: Depois do encerramento
- **WHEN** se consulta o mês do encerramento ou um posterior
- **THEN** a receita não é considerada, e os meses anteriores continuam iguais

#### Scenario: Cadastro por engano
- **WHEN** a receita é encerrada no próprio mês de início
- **THEN** ela não é considerada em mês algum

#### Scenario: Atualizar encerrada
- **WHEN** um membro tenta informar novo valor para uma receita encerrada
- **THEN** o sistema recusa
