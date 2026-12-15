# audit-trail Specification

## Purpose

Mantém, para cada registro persistido, a informação de quando e por quem ele foi criado e alterado pela última vez.

## Requirements

### Requirement: Auditoria de criação
O sistema SHALL registrar a data em UTC e o usuário na criação de todo dado auditável.

#### Scenario: Criação por usuário autenticado
- **WHEN** um usuário autenticado cria um registro
- **THEN** o registro guarda a data e o identificador desse usuário como criador, sem dados de atualização

#### Scenario: Criação sem usuário
- **WHEN** um registro é criado por uma ação anônima ou do próprio sistema
- **THEN** o registro guarda a data de criação e deixa o criador vazio

### Requirement: Auditoria de atualização
O sistema SHALL registrar a data em UTC e o usuário a cada alteração, preservando os dados de criação.

#### Scenario: Alteração
- **WHEN** um registro existente é alterado
- **THEN** os dados de atualização são preenchidos e os de criação permanecem iguais

### Requirement: Auditoria não informada pelo cliente
O sistema MUST determinar os dados de auditoria por conta própria.

#### Scenario: Valores forjados
- **WHEN** uma requisição envia valores para os campos de auditoria
- **THEN** esses valores são ignorados
