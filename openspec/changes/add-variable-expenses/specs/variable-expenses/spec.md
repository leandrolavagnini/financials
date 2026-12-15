# Spec Delta

## Purpose

Registra os gastos avulsos do grupo e os organiza por mês para acompanhamento.

## ADDED Requirements

### Requirement: Lançamento
O sistema SHALL permitir lançar despesa com descrição, valor maior que zero, data e categoria ativa.

#### Scenario: Lançamento válido
- **WHEN** um membro informa os quatro campos
- **THEN** a despesa passa a contar no mês da data

#### Scenario: Dados inválidos
- **WHEN** falta um campo ou o valor não é maior que zero
- **THEN** o sistema recusa e indica o campo

### Requirement: Consulta mensal
O sistema SHALL listar as despesas do mês escolhido e o total delas, abrindo no mês atual.

#### Scenario: Mudar de mês
- **WHEN** um membro navega para outro mês
- **THEN** vê somente as despesas com data naquele mês e o total

#### Scenario: Mês sem despesas
- **WHEN** o mês não tem lançamentos
- **THEN** a tela informa isso e mostra total zero

### Requirement: Correção e exclusão
O sistema SHALL permitir editar e excluir uma despesa variável.

#### Scenario: Data alterada para outro mês
- **WHEN** um membro muda a data para outro mês
- **THEN** a despesa sai de um mês e passa a contar no outro

#### Scenario: Exclusão
- **WHEN** um membro confirma a exclusão
- **THEN** a despesa deixa de aparecer e de contar

#### Scenario: Categoria desativada depois
- **WHEN** se edita uma despesa cuja categoria foi desativada
- **THEN** ela pode ser salva mantendo essa categoria
