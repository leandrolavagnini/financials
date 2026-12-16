# Spec Delta

## ADDED Requirements

### Requirement: Compra parcelada
O sistema SHALL permitir lançar uma compra em 2 a 48 parcelas mensais, informando o valor total.

#### Scenario: Parcelas nos meses seguintes
- **WHEN** um membro lança uma compra em 3 parcelas
- **THEN** cada uma conta em um mês, a partir do mês da data, e a soma é o total

#### Scenario: Dia inexistente no mês
- **WHEN** a data é 31 e o mês seguinte é mais curto
- **THEN** a parcela fica no último dia desse mês

#### Scenario: Exclusão
- **WHEN** um membro exclui uma parcela
- **THEN** pode escolher entre excluir só ela ou todas
