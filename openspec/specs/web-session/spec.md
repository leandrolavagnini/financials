# web-session Specification

## Purpose

Permite que a pessoa usuária entre pela interface web, continue conectada enquanto a sessão for válida e saia quando quiser.

## Requirements

### Requirement: Tela de login
O sistema SHALL oferecer uma tela para entrar com e-mail e senha.

#### Scenario: Credenciais corretas
- **WHEN** a pessoa informa e-mail e senha corretos
- **THEN** ela é levada à página que tentou abrir, ou à inicial

#### Scenario: Credenciais recusadas
- **WHEN** a API recusa as credenciais
- **THEN** a tela mostra uma mensagem em português sem dizer qual campo está errado

#### Scenario: Campos inválidos ou envio em andamento
- **WHEN** um campo está vazio ou inválido, ou o envio ainda não terminou
- **THEN** não há nova chamada à API e a tela indica o motivo

#### Scenario: API indisponível
- **WHEN** a API não responde
- **THEN** a tela informa a falha de conexão e permite tentar de novo

### Requirement: Telas protegidas
O sistema MUST impedir o acesso às telas autenticadas sem sessão.

#### Scenario: Visitante
- **WHEN** alguém sem sessão abre uma tela protegida
- **THEN** é levado ao login

#### Scenario: Login com sessão ativa
- **WHEN** alguém com sessão abre o login
- **THEN** é levado à página inicial

### Requirement: Sessão restaurada e renovada
O sistema SHALL manter a sessão enquanto o refresh token for válido, sem pedir a senha de novo.

#### Scenario: Atualização da página
- **WHEN** a pessoa atualiza a página com sessão válida
- **THEN** continua conectada na mesma tela

#### Scenario: Access token expirado
- **WHEN** uma chamada falha porque o access token expirou
- **THEN** a sessão é renovada e a chamada é repetida

#### Scenario: Várias abas
- **WHEN** duas abas precisam renovar ao mesmo tempo
- **THEN** ambas continuam conectadas

#### Scenario: Sessão encerrada pelo servidor
- **WHEN** a renovação é recusada
- **THEN** a pessoa é levada ao login

### Requirement: Saída
O sistema SHALL encerrar a sessão a pedido da pessoa usuária.

#### Scenario: Sair
- **WHEN** a pessoa escolhe sair
- **THEN** a sessão é encerrada na API e a tela de login aparece em todas as abas abertas

### Requirement: Token fora do armazenamento do navegador
O sistema MUST NOT gravar tokens em armazenamento persistente acessível a scripts.

#### Scenario: Após entrar
- **WHEN** a pessoa está conectada
- **THEN** `localStorage` e `sessionStorage` não contêm nenhum token
