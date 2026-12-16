# Proposal

## Why

A importação de faturas e extratos usa um provedor de IA externo. A chave de API precisa ser configurada pelo próprio grupo, dentro do aplicativo, e guardada com segurança. Isso é pré-requisito de `add-statement-import`.

## What Changes

- Tela para o grupo escolher o provedor (Anthropic, OpenAI ou Gemini), informar a chave e definir o modelo, com um sugerido por provedor.
- Uma configuração por grupo, compartilhada por todos os membros.
- A chave é guardada cifrada e nunca é devolvida pela API: só se informa que está configurada e os últimos caracteres.
- Botão para testar a chave com uma chamada mínima ao provedor antes de salvar.
- A chave não aparece em logs nem na trilha de auditoria.
- Interface comum de provedor de IA, com uma implementação para cada um dos três, usada pela importação.

## Capabilities

### New Capabilities

- `ai-settings`: configuração do provedor de IA, do modelo e da chave de API do grupo.

### Modified Capabilities

Nenhuma.

## Impact

Nova entidade ligada ao grupo, migration, DataProtection para cifrar a chave (com anel de chaves persistido em volume do container `api`), endpoints `/api/ai-settings`, clientes HTTP dos três provedores, tela e item de menu. Depende de `add-household-groups`.

Fora do escopo: papéis de administrador, chave por usuário e limite de uso ou custo.
