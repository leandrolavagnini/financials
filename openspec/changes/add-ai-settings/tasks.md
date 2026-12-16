# Tasks

## 1. Persistência e cifragem

- [x] 1.1 Criar a entidade `AiSettings` (grupo, provedor, modelo, chave cifrada, final da chave), o índice único por grupo e a migration, e verificar que a migration se aplica e que o filtro de grupo vale
- [x] 1.2 Configurar Data Protection com anel de chaves em diretório configurável e volume novo no `api` em `docker-compose.yml`, e verificar por teste que a chave cifrada é decifrada de volta e que o texto guardado não contém a chave

## 2. Provedores

- [x] 2.1 Criar `IAiClient` e a implementação da Anthropic por `HttpClient`, com modelo padrão em configuração, e verificar por teste com servidor HTTP falso a requisição enviada e o mapeamento de erros (chave recusada, modelo desconhecido, limite, indisponível)
- [x] 2.2 Criar as implementações da OpenAI e do Gemini, com a seleção pelo provedor, e verificar por testes equivalentes aos da Anthropic
- [x] 2.3 Verificar por teste que erros e logs de falha de qualquer provedor não contêm a chave nem o corpo da resposta externa

## 3. API

- [x] 3.1 Criar o serviço de configuração (consultar, salvar mantendo a chave quando em branco, remover, informar se está configurada, tratar chave ilegível) e verificar por teste os cenários da spec, inclusive isolamento entre grupos
- [x] 3.2 Criar os endpoints `/api/ai-settings` (`GET`, `PUT`, `DELETE`) e `POST /api/ai-settings/test` com tempo limite, e verificar por teste que nenhuma resposta contém a chave e que o teste com valores não salvos não altera a configuração

## 4. Aplicação web

- [x] 4.1 Criar a tela "IA" com provedor, modelo sugerido, campo de chave, Testar, Salvar e Remover com confirmação, adicionar rota e menu, e verificar por testes de componente, inclusive que a chave salva nunca é exibida
- [x] 4.2 Documentar no README a configuração da IA e o volume das chaves de cifragem

## 5. Integração

- [x] 5.1 No ambiente em container, salvar uma chave, reiniciar o `api` e verificar que a configuração continua legível; apagar o volume das chaves e verificar que a IA passa a constar como não configurada
