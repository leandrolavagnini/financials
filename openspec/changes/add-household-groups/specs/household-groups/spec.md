# Spec Delta

## Purpose

Reúne as pessoas que compartilham um orçamento e garante que os dados de um grupo não sejam vistos por outro.

## ADDED Requirements

### Requirement: Grupo da conta
O sistema SHALL manter cada conta em exatamente um grupo, criado junto com a conta.

#### Scenario: Conta nova
- **WHEN** uma pessoa cria uma conta
- **THEN** ela passa a ser a única integrante de um grupo novo

### Requirement: Consulta dos membros
O sistema SHALL mostrar a cada pessoa os membros do seu grupo.

#### Scenario: Lista
- **WHEN** a pessoa abre a tela do grupo
- **THEN** vê o e-mail de todos os membros, inclusive o seu

### Requirement: Adição de membro
O sistema SHALL permitir que um membro traga para o grupo uma conta existente, informando o e-mail.

#### Scenario: Conta existente
- **WHEN** um membro informa o e-mail de uma conta de outro grupo
- **THEN** essa pessoa passa para o grupo dele e deixa o grupo anterior

#### Scenario: Dados do grupo anterior
- **WHEN** a pessoa adicionada tinha lançamentos no grupo anterior
- **THEN** eles permanecem no grupo anterior, sem serem apagados nem transferidos

#### Scenario: E-mail sem conta
- **WHEN** o e-mail informado não tem conta
- **THEN** o sistema avisa e não altera o grupo

#### Scenario: Já é membro
- **WHEN** o e-mail é de alguém que já está no grupo
- **THEN** o sistema avisa e não altera o grupo

### Requirement: Direitos iguais
O sistema SHALL permitir que todo membro veja e edite os dados do grupo.

#### Scenario: Lançamento de outro membro
- **WHEN** um membro abre um registro criado por outro membro do grupo
- **THEN** pode vê-lo e alterá-lo

### Requirement: Isolamento entre grupos
O sistema MUST limitar toda consulta e alteração aos dados do grupo atual da pessoa conectada.

#### Scenario: Registro de outro grupo
- **WHEN** alguém pede um registro de outro grupo pelo identificador
- **THEN** o sistema responde 404 e nada é alterado

#### Scenario: Mudança de grupo
- **WHEN** uma pessoa conectada é movida para outro grupo
- **THEN** a chamada seguinte já usa os dados do novo grupo
