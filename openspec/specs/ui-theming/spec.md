# ui-theming Specification

## Purpose

Controla a aparência da aplicação: a escolha entre claro e escuro e as cores principais de cada projeto.

## Requirements

### Requirement: Escolha de tema
O sistema SHALL permitir escolher tema claro, escuro ou o do sistema, também na tela de login.

#### Scenario: Primeiro acesso
- **WHEN** não há escolha salva
- **THEN** a aplicação segue o tema do sistema operacional

#### Scenario: Escolha lembrada
- **WHEN** a pessoa escolhe um tema e volta depois
- **THEN** a aplicação abre nesse tema, sem mostrar antes o outro

### Requirement: Cores em um único lugar
O sistema SHALL definir as cores principais de toda a interface em um único arquivo.

#### Scenario: Troca de cor
- **WHEN** a cor primária é alterada nesse arquivo e a aplicação é recompilada
- **THEN** login, barra, menu e botões passam a usar a nova cor nos temas correspondentes

### Requirement: Legibilidade
O sistema MUST manter contraste mínimo de 4,5:1 no texto, nos dois temas, com as cores padrão.

#### Scenario: Conferência
- **WHEN** as combinações de texto e fundo padrão são medidas
- **THEN** todas atingem o mínimo
