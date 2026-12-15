# Design

## Context

Ver `proposal.md`. A origem é `C:\workspace\BaseProject`: .NET 10 em camadas, PostgreSQL, Angular 22 com Angular Material e Docker Compose.

Regras herdadas, que valem também para as mudanças seguintes:

- Código, nomes e mensagens técnicas em inglês americano; textos de tela em português.
- Nenhum comentário no código, inclusive nos arquivos gerados.
- Usar as skills `angular-developer`, `frontend-design`, `dotnet-webapi` e `dotnet-best-practices`. A `angular-component` está descontinuada.

## Goals / Non-Goals

**Goals:** ter o projeto compilando, testado e no ar com nome próprio, sem dividir dados com o BaseProject.

**Non-Goals:** funcionalidade nova; manter sincronia futura com o BaseProject.

## Decisions

- **Copiar os arquivos em vez de clonar.** O histórico do BaseProject não interessa a este produto.
- **Deixar de fora** `.git`, `bin`, `obj`, `node_modules`, `dist`, `.angular`, `logs`, `TestResults`, `.env` e `openspec/changes`.
- **Manter a configuração e as skills do OpenSpec daqui** e copiar apenas `openspec/specs` e as demais skills.
- **Trocar o `name` do compose para `financials`**, o que separa os volumes. Banco, usuário e emissor do token também mudam.
- **Manter as portas padrão** (4200, 8080 e 5432), já configuráveis no `.env`.

## Risks / Trade-offs

- [Portas em conflito com o BaseProject no ar] → parar o outro ambiente ou trocar as portas no `.env`.
- [Nome antigo esquecido] → busca por `baseproject`, sem diferenciar maiúsculas, como verificação.
- [Correções futuras no BaseProject não chegam aqui] → portar manualmente quando necessário.
