# application-logging Specification

## Purpose

Fornece logs estruturados da aplicação, com destinos escolhidos por configuração, para diagnóstico e operação.

## Requirements

### Requirement: Destinos configuráveis
O sistema SHALL gravar logs nos destinos habilitados por configuração, sem alteração de código.

#### Scenario: Configuração padrão
- **WHEN** a aplicação inicia sem ajustes de log
- **THEN** os logs aparecem no console e em arquivo

#### Scenario: Banco ou Seq habilitado
- **WHEN** o destino de banco ou o Seq é habilitado por configuração
- **THEN** os logs também são gravados nele

### Requirement: Contexto de requisição
O sistema SHALL registrar cada requisição com método, caminho, status, duração, identificador de correlação e, quando houver, o usuário.

#### Scenario: Requisição processada
- **WHEN** uma requisição termina
- **THEN** existe um log estruturado com essas informações

### Requirement: Dados sensíveis fora dos logs
O sistema MUST NOT registrar senhas, tokens ou chaves.

#### Scenario: Entrada de usuário
- **WHEN** um usuário se registra, entra ou renova a sessão
- **THEN** nenhum log contém a senha ou os tokens

### Requirement: Falha de destino isolada
O sistema SHALL continuar atendendo requisições quando um destino de log falhar.

#### Scenario: Destino indisponível
- **WHEN** um destino habilitado está indisponível
- **THEN** as requisições são atendidas normalmente
