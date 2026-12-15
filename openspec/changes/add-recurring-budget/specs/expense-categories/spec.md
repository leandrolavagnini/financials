# Spec Delta

## Purpose

Classifica as despesas do grupo para mostrar para onde o dinheiro vai, com uma lista que cada grupo ajusta.

## ADDED Requirements

### Requirement: Lista inicial
O sistema SHALL dar a cada grupo as categorias Moradia, Alimentação, Transporte, Saúde, Educação, Lazer e Outros.

#### Scenario: Grupo novo
- **WHEN** um grupo é criado
- **THEN** essas categorias estão disponíveis para ele

#### Scenario: Grupo anterior à funcionalidade
- **WHEN** um grupo já existia antes das categorias
- **THEN** recebe a mesma lista

### Requirement: Manutenção das categorias
O sistema SHALL permitir criar e renomear categorias com nome único no grupo, sem diferenciar maiúsculas.

#### Scenario: Renomear
- **WHEN** um membro renomeia uma categoria
- **THEN** o novo nome aparece também nos meses anteriores

#### Scenario: Nome repetido
- **WHEN** um membro usa o nome de outra categoria do grupo
- **THEN** o sistema recusa e informa o motivo

### Requirement: Desativação
O sistema SHALL permitir desativar e reativar uma categoria, sem apagá-la.

#### Scenario: Categoria desativada
- **WHEN** uma categoria é desativada
- **THEN** deixa de ser oferecida em novos lançamentos e continua nos já existentes
