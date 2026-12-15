# app-layout Specification

## Purpose

Dá às telas autenticadas uma estrutura comum, com barra superior e navegação lateral que se adapta ao espaço disponível.

## Requirements

### Requirement: Estrutura comum
O sistema SHALL exibir nas telas autenticadas a barra superior, o menu lateral e o conteúdo.

#### Scenario: Página inicial
- **WHEN** a pessoa conectada abre a página inicial
- **THEN** vê o nome da aplicação, o menu, a escolha de tema, a opção de sair e o conteúdo

#### Scenario: Tela de login
- **WHEN** o login é exibido
- **THEN** o menu lateral não aparece

### Requirement: Menu retrátil
O sistema SHALL permitir recolher e expandir o menu lateral, lembrando a escolha.

#### Scenario: Recolher
- **WHEN** a pessoa recolhe o menu
- **THEN** restam os ícones, cada um com seu nome acessível, e o conteúdo ganha o espaço

#### Scenario: Retorno
- **WHEN** a pessoa volta à aplicação
- **THEN** o menu aparece como ela deixou

### Requirement: Telas estreitas
O sistema SHALL apresentar o menu como gaveta sobre o conteúdo em telas com menos de 768px.

#### Scenario: Navegar pelo celular
- **WHEN** a pessoa abre o menu e escolhe um item
- **THEN** a tela é aberta e a gaveta se fecha
