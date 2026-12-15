# Spec Delta

## Purpose

Define quanto das receitas o grupo pretende destinar a investimentos em cada mês, preservando o histórico.

## ADDED Requirements

### Requirement: Percentual sugerido
O sistema SHALL permitir definir um percentual das receitas, de 0 a 100, a partir de um mês escolhido.

#### Scenario: Primeiro percentual
- **WHEN** um membro informa 20 sem mudar o mês sugerido
- **THEN** 20% passa a valer a partir do mês atual

#### Scenario: Mudança em outro mês
- **WHEN** um membro informa 25 a partir de um mês sem registro
- **THEN** os meses anteriores continuam com 20%

#### Scenario: Mesmo mês
- **WHEN** o mês escolhido já tem percentual
- **THEN** o novo percentual o substitui

#### Scenario: Fora do intervalo
- **WHEN** o percentual é menor que 0 ou maior que 100
- **THEN** o sistema recusa

#### Scenario: Sem definição
- **WHEN** se consulta um mês sem percentual vigente
- **THEN** o percentual é informado como não definido

### Requirement: Histórico do percentual
O sistema SHALL mostrar todos os percentuais registrados com seus meses de início.

#### Scenario: Consulta
- **WHEN** um membro abre o histórico
- **THEN** vê os percentuais em ordem de mês
