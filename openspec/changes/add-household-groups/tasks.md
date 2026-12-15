# Tasks

## 1. Domínio e isolamento

- [x] 1.1 Criar `HouseholdGroup`, `GroupId` no usuário e a migration que atende usuários existentes, e verificar que ela se aplica a um banco com usuários
- [x] 1.2 Criar o grupo no registro e verificar por teste que conta nova fica sozinha no grupo e que falha no registro não deixa grupo órfão
- [x] 1.3 Implementar `IGroupOwned`, filtro global e preenchimento automático, e verificar por teste que um grupo não lê nem altera dados de outro

## 2. API

- [x] 2.1 Criar a consulta de membros e a adição por e-mail e verificar por teste cada cenário da spec

## 3. Aplicação web

- [x] 3.1 Criar a tela "Grupo" com membros, adição e confirmação, adicionar rota e item de menu, e verificar por testes de componente sucesso e avisos

## 4. Integração

- [x] 4.1 No ambiente em container, criar duas contas, adicionar uma à outra e verificar que a sessão já aberta passa a ver o novo grupo
