# api-conventions Specification

## Purpose

Define como a API se documenta e como comunica erros aos seus consumidores.

## Requirements

### Requirement: Documentação interativa
O sistema SHALL publicar o documento OpenAPI e a interface Swagger no ambiente de desenvolvimento.

#### Scenario: Desenvolvimento
- **WHEN** alguém acessa `/swagger` em desenvolvimento
- **THEN** a interface lista os endpoints e permite chamá-los informando um token

#### Scenario: Fora do desenvolvimento
- **WHEN** alguém acessa `/swagger` ou o documento OpenAPI em outro ambiente
- **THEN** o sistema responde 404

### Requirement: Erros padronizados
O sistema SHALL responder erros no formato Problem Details, sem expor detalhes internos.

#### Scenario: Falha inesperada
- **WHEN** ocorre uma exceção não tratada
- **THEN** o sistema responde 500 em Problem Details, sem mensagem de exceção ou stack trace, e registra o erro no log
