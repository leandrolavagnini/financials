# Proposal

## Why

A aplicação de controle financeiro começa a partir do BaseProject, que já entrega API, banco, login e aplicação web. A pasta do projeto hoje só tem o OpenSpec.

## What Changes

- Copiar o código, a configuração de containers, as specs principais e as skills do BaseProject para este repositório.
- Renomear `BaseProject` para `Financials` em namespaces, projetos, containers, banco, tokens e telas.
- Iniciar um repositório git próprio, sem o histórico do BaseProject.

## Capabilities

### New Capabilities

Nenhuma. As specs do BaseProject são copiadas sem mudança de requisito (`skip_specs: true`).

### Modified Capabilities

Nenhuma.

## Impact

Cria `backend/`, `frontend/`, `docker-compose.yml`, `.env.example` e `README.md`, e preenche `openspec/specs/`. O BaseProject não é alterado.
