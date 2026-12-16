# Spec Delta

## Purpose

Lê faturas de cartão e extratos bancários enviados pelo usuário, identifica os gastos, classifica cada um em uma categoria e os registra como despesas variáveis depois de uma revisão.

## ADDED Requirements

### Requirement: Envio do arquivo
O sistema SHALL aceitar o envio de um arquivo PDF, CSV ou OFX por vez, de até 10 MB, e SHALL exigir que o grupo tenha IA configurada.

#### Scenario: Arquivo aceito
- **WHEN** um membro envia um arquivo PDF, CSV ou OFX dentro do limite
- **THEN** o sistema o analisa e mostra a prévia

#### Scenario: Formato ou tamanho não aceito
- **WHEN** o arquivo tem outro formato ou passa de 10 MB
- **THEN** o sistema recusa e informa o formato aceito e o limite

#### Scenario: IA não configurada
- **WHEN** o grupo não tem IA configurada
- **THEN** o sistema não analisa o arquivo e orienta a configurar a IA primeiro

#### Scenario: Arquivo ilegível
- **WHEN** o arquivo está corrompido, protegido por senha ou não contém lançamentos
- **THEN** o sistema informa o motivo e não mostra prévia

### Requirement: Identificação dos lançamentos
O sistema SHALL extrair do arquivo cada lançamento com data, descrição e valor.

#### Scenario: Arquivo OFX
- **WHEN** o arquivo é OFX
- **THEN** os lançamentos vêm dos campos do próprio arquivo, sem depender de interpretação da IA, e o que sai da conta é tratado como gasto

#### Scenario: Arquivo CSV
- **WHEN** o arquivo é CSV com separador, formato de data e decimal usados no Brasil ou em formato internacional
- **THEN** o sistema identifica as colunas de data, descrição e valor e extrai os lançamentos

#### Scenario: Arquivo PDF
- **WHEN** o arquivo é uma fatura ou extrato em PDF, inclusive digitalizado
- **THEN** o sistema extrai os lançamentos listados, sem somar totais, saldos ou pagamentos como gastos

#### Scenario: Data sem ano
- **WHEN** a fatura mostra apenas dia e mês
- **THEN** o sistema infere o ano pelo período da fatura

#### Scenario: Linha que não se pode ler
- **WHEN** uma linha não tem data ou valor reconhecíveis
- **THEN** ela é omitida da prévia e o sistema informa quantas linhas foram omitidas

### Requirement: Classificação dos gastos
O sistema SHALL atribuir a cada gasto uma das categorias ativas do grupo, e SHALL usar "Outros" quando não houver correspondência segura.

#### Scenario: Categoria reconhecida
- **WHEN** a descrição indica claramente uma categoria do grupo
- **THEN** o gasto vem com essa categoria

#### Scenario: Categoria incerta
- **WHEN** a IA não consegue escolher com segurança
- **THEN** o gasto vem com a categoria "Outros"

#### Scenario: Categorias personalizadas
- **WHEN** o grupo criou ou desativou categorias
- **THEN** a classificação usa somente as categorias ativas do grupo

#### Scenario: Resposta inválida da IA
- **WHEN** a IA devolve uma categoria que não existe no grupo
- **THEN** o gasto vem com "Outros"

### Requirement: Entradas que não são gasto
O sistema SHALL separar as entradas que não representam gasto, como salário, estorno, transferência recebida e pagamento da fatura do cartão, e SHALL deixá-las desmarcadas na prévia com o motivo.

#### Scenario: Crédito no extrato
- **WHEN** o extrato tem uma entrada de dinheiro
- **THEN** ela aparece desmarcada como "não é gasto"

#### Scenario: Pagamento da fatura
- **WHEN** o extrato do banco tem o pagamento da fatura do cartão
- **THEN** ele aparece desmarcado, para não duplicar os gastos da fatura

#### Scenario: Incluir mesmo assim
- **WHEN** o usuário marca uma entrada desmarcada
- **THEN** ela é salva como despesa

### Requirement: Prévia antes de salvar
O sistema SHALL mostrar todos os lançamentos encontrados para revisão e MUST NOT criar nenhuma despesa até a confirmação.

#### Scenario: Revisão
- **WHEN** a prévia é exibida
- **THEN** cada lançamento mostra data, descrição, valor, categoria sugerida e situação, e o usuário pode editar esses campos e marcar ou desmarcar o lançamento

#### Scenario: Abandono
- **WHEN** o usuário sai da prévia sem confirmar
- **THEN** nenhuma despesa é criada

#### Scenario: Nada marcado
- **WHEN** nenhum lançamento está marcado
- **THEN** o sistema impede a confirmação

### Requirement: Duplicatas
O sistema SHALL detectar lançamentos já importados antes e deixá-los desmarcados na prévia como duplicados.

#### Scenario: Mesmo arquivo enviado de novo
- **WHEN** o usuário envia de novo um arquivo já importado
- **THEN** todos os lançamentos aparecem como duplicados e desmarcados

#### Scenario: Compras idênticas no mesmo dia
- **WHEN** um arquivo tem duas compras com mesma data, descrição e valor, e só uma foi importada antes
- **THEN** uma aparece como duplicada e a outra como nova

#### Scenario: Despesa editada depois
- **WHEN** uma despesa importada teve descrição, data ou valor alterados e o arquivo é enviado de novo
- **THEN** o lançamento correspondente ainda aparece como duplicado

#### Scenario: Salvar mesmo assim
- **WHEN** o usuário marca um lançamento duplicado e confirma
- **THEN** ele é salvo como nova despesa

### Requirement: Confirmação
O sistema SHALL criar uma despesa variável para cada lançamento marcado, com origem "importada", contando no mês da data de cada lançamento.

#### Scenario: Confirmar
- **WHEN** o usuário confirma a prévia
- **THEN** cada lançamento marcado vira despesa variável com a descrição, o valor, a data e a categoria revisados, e o sistema informa quantas foram criadas

#### Scenario: Datas em meses diferentes
- **WHEN** os lançamentos marcados têm datas de meses diferentes
- **THEN** cada despesa conta no mês de sua própria data

#### Scenario: Dados inválidos na confirmação
- **WHEN** um lançamento marcado tem valor não maior que zero, descrição vazia ou categoria inativa
- **THEN** o sistema recusa a confirmação inteira e indica o lançamento

#### Scenario: Despesas importadas no resumo
- **WHEN** as despesas são criadas
- **THEN** elas entram nos totais do mês e no resumo como qualquer despesa variável

### Requirement: Reclassificação
O sistema SHALL permitir alterar a categoria, e os demais campos, de uma despesa importada depois de salva.

#### Scenario: Trocar a categoria
- **WHEN** um membro altera a categoria de uma despesa importada
- **THEN** ela passa a contar na nova categoria nos totais do mês

#### Scenario: Origem preservada
- **WHEN** uma despesa importada é editada
- **THEN** ela continua marcada como importada

#### Scenario: Identificação na lista
- **WHEN** um membro vê as despesas do mês
- **THEN** as importadas têm uma indicação visual que as distingue das lançadas à mão

### Requirement: Privacidade dos arquivos
O sistema MUST NOT guardar o arquivo enviado e MUST NOT registrar em logs o conteúdo do arquivo nem os lançamentos extraídos.

#### Scenario: Após a análise
- **WHEN** a análise termina ou falha
- **THEN** o arquivo não permanece armazenado no sistema

#### Scenario: Envio ao provedor
- **WHEN** o arquivo é OFX ou CSV
- **THEN** a classificação envia ao provedor de IA apenas as descrições dos lançamentos, sem datas nem valores, e a identificação das colunas do CSV envia somente o cabeçalho e as primeiras linhas

#### Scenario: Falha na análise
- **WHEN** a análise falha por erro do provedor
- **THEN** o usuário recebe uma mensagem geral e o log não contém o conteúdo do arquivo
