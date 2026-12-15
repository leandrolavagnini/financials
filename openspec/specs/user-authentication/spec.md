# user-authentication Specification

## Purpose

Permite que pessoas criem uma conta, iniciem, renovem e encerrem sessões para usar os recursos protegidos da API.

## Requirements

### Requirement: Registro de usuário
O sistema SHALL permitir criar uma conta com e-mail e senha.

#### Scenario: Registro válido
- **WHEN** um visitante envia um e-mail ainda não usado e uma senha que atende à política
- **THEN** a conta é criada e o sistema responde 201

#### Scenario: E-mail já usado
- **WHEN** um visitante envia um e-mail que já possui conta
- **THEN** o sistema responde 409 e não cria outra conta

#### Scenario: Dados inválidos
- **WHEN** o e-mail é malformado ou a senha não atende à política
- **THEN** o sistema responde 400 indicando os campos inválidos

### Requirement: Entrada com credenciais
O sistema SHALL emitir um access token e um refresh token para credenciais válidas.

#### Scenario: Credenciais corretas
- **WHEN** o usuário envia e-mail e senha corretos
- **THEN** o sistema responde 200 com o access token no corpo e o refresh token em cookie

#### Scenario: Credenciais incorretas
- **WHEN** o e-mail não existe ou a senha está errada
- **THEN** o sistema responde 401 com a mesma mensagem nos dois casos

### Requirement: Bloqueio por tentativas
O sistema MUST bloquear temporariamente a conta após tentativas seguidas de senha errada.

#### Scenario: Limite atingido
- **WHEN** ocorrem 5 senhas erradas seguidas para a mesma conta
- **THEN** novas entradas são recusadas por 15 minutos, mesmo com a senha correta

### Requirement: Renovação de sessão
O sistema SHALL trocar um refresh token válido por um novo par de tokens e invalidar o anterior.

#### Scenario: Token válido
- **WHEN** a requisição traz um cookie com refresh token válido
- **THEN** o sistema responde 200 com um novo access token e substitui o cookie

#### Scenario: Token usado, revogado ou expirado
- **WHEN** o refresh token já foi usado, revogado ou expirou, ou não há cookie
- **THEN** o sistema responde 401

### Requirement: Encerramento de sessão
O sistema SHALL revogar o refresh token quando o usuário autenticado sair.

#### Scenario: Saída
- **WHEN** um usuário autenticado pede para sair
- **THEN** o sistema responde 204, apaga o cookie e o token não renova mais a sessão

### Requirement: Proteção de recursos
O sistema MUST recusar o acesso a recursos protegidos sem um access token válido.

#### Scenario: Sem token válido
- **WHEN** uma requisição a um recurso protegido não traz token, ou traz um token inválido ou expirado
- **THEN** o sistema responde 401

### Requirement: Refresh token protegido
O sistema MUST entregar e receber o refresh token somente em cookie inacessível a scripts, restrito aos endpoints de autenticação e não enviado por outros sites.

#### Scenario: Cookie emitido
- **WHEN** um login ou uma renovação é aceito
- **THEN** o cookie é `HttpOnly`, `SameSite=Strict`, `Secure` e restrito a `/api/auth`, e o corpo não contém o refresh token; `Secure` vem ligado e só é desligado por configuração, para desenvolvimento
