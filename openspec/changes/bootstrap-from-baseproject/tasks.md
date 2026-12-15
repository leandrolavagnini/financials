# Tasks

## 1. Cópia

- [x] 1.1 Copiar o BaseProject sem os itens excluídos no design e verificar que `openspec list --specs` lista as oito specs herdadas
- [x] 1.2 Iniciar o repositório git e verificar que `git status` não mostra `.env`, `bin`, `obj` nem `node_modules`

## 2. Renomeação

- [x] 2.1 Renomear solução, projetos, pastas e namespaces do backend para `Financials` e verificar que `dotnet test backend/Financials.slnx` passa
- [x] 2.2 Renomear o nome exibido e o título da aplicação web e verificar que `npm --prefix frontend test -- --watch=false` passa
- [x] 2.3 Renomear compose, banco, emissor do token, `.env.example` e README e verificar que uma busca por `baseproject` não encontra nada fora do planejamento em `openspec/changes`

## 3. Integração

- [x] 3.1 Subir com `docker compose up -d --build --wait` e verificar `/health`, o registro de um usuário e o login na aplicação web
