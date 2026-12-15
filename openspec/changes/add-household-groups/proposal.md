# Proposal

## Why

O orçamento é compartilhado por uma família. Receitas e despesas precisam pertencer a um grupo, e um grupo não pode ver os dados de outro. Fazer isso antes dos lançamentos evita migrar dados depois.

## What Changes

- Cada conta nasce com um grupo próprio; cada pessoa está em um só grupo.
- Um membro adiciona outra pessoa pelo e-mail de uma conta existente, que passa para o seu grupo.
- Todos os membros têm os mesmos direitos.
- Tela para ver os membros e adicionar alguém.
- Os dados de domínio passam a ser isolados por grupo.

## Capabilities

### New Capabilities

- `household-groups`: grupos, membros e isolamento dos dados entre grupos.

### Modified Capabilities

Nenhuma.

## Impact

Nova entidade e coluna de grupo no usuário, migration, endpoints `/api/group`, registro de usuário, item de menu e tela. Depende de `bootstrap-from-baseproject`.
