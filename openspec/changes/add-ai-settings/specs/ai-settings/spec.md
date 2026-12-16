# Spec Delta

## Purpose

Permite que o grupo escolha o provedor de IA, o modelo e informe a própria chave de API, usados pelas funcionalidades que dependem de IA.

## ADDED Requirements

### Requirement: Configuração por grupo
O sistema SHALL guardar uma única configuração de IA por grupo, com provedor (Anthropic, OpenAI ou Gemini), modelo e chave de API, compartilhada por todos os membros.

#### Scenario: Configurar pela primeira vez
- **WHEN** um membro escolhe o provedor, informa a chave e salva
- **THEN** a configuração passa a valer para todos os membros do grupo

#### Scenario: Trocar de provedor
- **WHEN** um membro salva outro provedor e outra chave
- **THEN** a configuração anterior é substituída, sem manter a chave antiga

#### Scenario: Isolamento entre grupos
- **WHEN** um membro consulta a configuração
- **THEN** vê somente a do seu grupo

#### Scenario: Dados inválidos
- **WHEN** falta o provedor, o modelo ou a chave, ou o provedor não é um dos três suportados
- **THEN** o sistema recusa e indica o campo

### Requirement: Modelo sugerido
O sistema SHALL sugerir um modelo padrão para cada provedor e permitir informar outro.

#### Scenario: Escolher provedor
- **WHEN** um membro seleciona um provedor sem informar o modelo
- **THEN** o campo vem preenchido com o modelo sugerido desse provedor

### Requirement: Proteção da chave
O sistema MUST guardar a chave cifrada e MUST NOT devolvê-la, nem registrá-la em logs ou mensagens de erro.

#### Scenario: Consulta da configuração
- **WHEN** um membro consulta a configuração
- **THEN** recebe o provedor, o modelo, se há chave configurada e os quatro últimos caracteres da chave, nunca a chave inteira

#### Scenario: Salvar sem trocar a chave
- **WHEN** um membro altera só o modelo e deixa a chave em branco
- **THEN** a chave guardada é mantida

#### Scenario: Falha do provedor
- **WHEN** uma chamada ao provedor falha
- **THEN** o log e a resposta ao usuário não contêm a chave

### Requirement: Teste da chave
O sistema SHALL permitir testar o provedor, o modelo e a chave com uma chamada mínima, informando se funcionaram.

#### Scenario: Chave válida
- **WHEN** um membro pede o teste e o provedor aceita a chave e o modelo
- **THEN** o sistema informa sucesso

#### Scenario: Chave ou modelo recusado
- **WHEN** o provedor recusa a chave ou não reconhece o modelo
- **THEN** o sistema informa o motivo em termos gerais, sem repetir a chave

#### Scenario: Provedor indisponível
- **WHEN** o provedor não responde dentro do tempo limite
- **THEN** o sistema informa que não foi possível testar

#### Scenario: Testar antes de salvar
- **WHEN** um membro testa valores ainda não salvos
- **THEN** o teste usa esses valores e a configuração salva não muda

### Requirement: Remoção da chave
O sistema SHALL permitir remover a configuração de IA do grupo.

#### Scenario: Remover
- **WHEN** um membro confirma a remoção
- **THEN** a chave é apagada e o grupo passa a constar como sem IA configurada

### Requirement: Estado da configuração
O sistema SHALL informar a qualquer funcionalidade se o grupo tem IA configurada.

#### Scenario: Grupo sem configuração
- **WHEN** não há configuração salva
- **THEN** a consulta indica que a IA não está configurada

#### Scenario: Chave ilegível
- **WHEN** a chave guardada não pode mais ser decifrada
- **THEN** o sistema trata a IA como não configurada e pede para informar a chave de novo
