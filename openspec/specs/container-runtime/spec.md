# container-runtime Specification

## Purpose

Permite executar a aplicação web, a API e seu banco de dados em containers, sem instalar o banco ou o runtime na máquina.

## Requirements

### Requirement: Ambiente completo com um comando
O sistema SHALL subir a API e o banco com `docker compose up`, a partir de um `.env` preenchido pelo modelo.

#### Scenario: Primeira execução
- **WHEN** o desenvolvedor copia o modelo para `.env` e executa o comando
- **THEN** o banco é criado e atualizado, e a API atende na porta 8080

### Requirement: Dados persistentes
O sistema SHALL preservar o banco e os arquivos de log quando os containers forem recriados.

#### Scenario: Recriação
- **WHEN** os containers são removidos e recriados sem apagar os volumes
- **THEN** os dados e os logs anteriores continuam disponíveis

### Requirement: Verificação de saúde
O sistema SHALL informar se a API está apta a atender, incluindo o acesso ao banco.

#### Scenario: Banco disponível
- **WHEN** `/health` é consultado com o banco acessível
- **THEN** o sistema responde 200

#### Scenario: Banco indisponível
- **WHEN** `/health` é consultado sem acesso ao banco
- **THEN** o sistema responde 503

### Requirement: Segredos fora da imagem
O sistema MUST receber senhas e chaves apenas por variáveis de ambiente.

#### Scenario: Chave ausente
- **WHEN** a API inicia sem a chave de assinatura dos tokens
- **THEN** a inicialização falha com uma mensagem que indica a configuração ausente

### Requirement: Aplicação web no ambiente
O sistema SHALL subir a aplicação web junto com a API, servindo ambas pelo mesmo endereço.

#### Scenario: Acesso pelo navegador
- **WHEN** o ambiente está no ar
- **THEN** a aplicação responde na porta 4200, configurável, e suas chamadas a `/api` chegam à API

#### Scenario: Rota interna
- **WHEN** alguém abre ou atualiza diretamente uma rota da aplicação
- **THEN** a aplicação é entregue em vez de 404
