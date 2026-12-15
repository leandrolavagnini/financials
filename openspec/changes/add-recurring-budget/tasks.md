# Tasks

## 1. Categorias

- [x] 1.1 Criar a entidade, a lista inicial para grupos novos e existentes e a migration, e verificar por teste os dois casos
- [x] 1.2 Criar os endpoints de criar, renomear, desativar e reativar e verificar por teste os cenários de `expense-categories`
- [x] 1.3 Criar a tela "Orçamento", com rota, menu e a aba de categorias, e verificar por testes de componente

## 2. Receitas e custos fixos

- [x] 2.1 Implementar a regra de vigência e encerramento no domínio e verificar com testes unitários os cenários de mês
- [x] 2.2 Criar entidades e migration com unicidade por item e mês e verificar que a migration se aplica
- [x] 2.3 Criar os endpoints e verificar por teste os cenários de `income` e `fixed-expenses`, inclusive isolamento entre grupos
- [x] 2.4 Criar as abas com cadastro, atualização com mês, histórico e encerramento, e verificar por testes de componente

## 3. Percentual de investimento

- [x] 3.1 Criar entidade, migration e endpoints e verificar por teste os cenários de `investment-target`
- [x] 3.2 Criar a aba com percentual, mês e histórico e verificar por testes de componente

## 4. Integração

- [x] 4.1 No ambiente em container, registrar um salário em janeiro e um reajuste em maio e verificar que o histórico mostra os dois
