# Design

## Context

Ver `proposal.md`. A base tem ASP.NET Core Identity, `BasicEntity` e um interceptor de auditoria, sem nenhum conceito de propriedade dos dados. As regras de código estão em `bootstrap-from-baseproject/design.md`.

## Goals / Non-Goals

**Goals:** isolamento aplicado em um só lugar, valendo para as entidades criadas depois.

**Non-Goals:** remover membro ou sair do grupo, convite com aceite, papéis, participar de vários grupos, envio de e-mail.

## Decisions

- **Entidade `HouseholdGroup` e `GroupId` no usuário.** Uma tabela de participação só faria sentido com vários grupos por pessoa.
- **Grupo lido do banco a cada requisição, não do token.** Com o grupo no JWT, a mudança só valeria após a renovação.
- **Interface `IGroupOwned` com filtro global de consulta no EF Core,** e interceptor que preenche `GroupId` na inclusão. Filtrar em cada endpoint é fácil de esquecer.
- **O cliente nunca informa o grupo.**
- **Registro cria usuário e grupo na mesma transação.**

## Risks / Trade-offs

- [Qualquer membro move uma conta sem o aceite dela, que passa a ver os dados do grupo e perde acesso aos seus] → aceito para uso entre pessoas de confiança; exigir aceite antes de abrir o sistema a terceiros.
- [Adição por engano não tem volta, por não haver remoção] → a tela pede confirmação, explicando o efeito.
- [Grupo sem membros guarda dados inacessíveis] → aceito; nada é apagado.
- [A resposta revela se um e-mail tem conta] → só para pessoas autenticadas; o registro já revela o mesmo.

## Migration Plan

A migration cria um grupo para cada usuário existente antes de tornar `GroupId` obrigatório.
