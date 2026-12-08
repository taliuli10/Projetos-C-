# Projeto ERP v0.17.0

A versão acrescenta inventário físico por produto e depósito. O operador pode contar um item, conferir a diferença e rastrear o ajuste no histórico de estoque.

## Fiscal de demonstração

Em **Operações → Pedidos**, selecione uma venda expedida e use **Gerar documento fictício**. Em **Fiscal (simulação)**, consulte o número interno, o emitente fictício de Vitória–ES, o destinatário, a mercadoria e o valor. O cancelamento exige motivo e preserva o histórico. Os documentos servem para treinamento e não são transmitidos à SEFAZ nem à prefeitura.

## Tesouraria

Em **Financeiro**, filtre títulos vencidos, em aberto ou baixados. Selecione o título e a conta de caixa ou banco e confirme a baixa. A aba **Caixa e bancos** mostra o saldo dos lançamentos desta versão. Baixas anteriores continuam consultáveis com a conta em branco. **Fluxo previsto** reúne os títulos em aberto por vencimento.

No **Extrato (simulação)**, registre uma linha fictícia identificada por referência, data, conta, crédito ou débito e valor. Depois selecione a linha e o lançamento interno. A conciliação aceita correspondência exata nesses quatro campos e uma única associação por lançamento.

## Ordens com vários itens

Em **Montar ordem**, selecione compra ou venda, parceiro, depósito e vencimento. Inclua cada produto com quantidade, preço e desconto percentual e confirme o conjunto. O preço líquido unitário é arredondado em centavos. A aba **Ordens** permite reservar todos os itens da venda em uma operação. Compras abertas e vendas reservadas aceitam atendimentos parciais em **Consultar itens → Receber / expedir item**.

Cada atendimento gera um movimento e um título no financeiro. A coluna **Ordem** em **Pedidos** identifica a origem. O valor das parcelas entregues considera o arredondamento acumulado do item. Cancelar o saldo pendente libera apenas as reservas restantes e preserva as entregas efetuadas.

## Devoluções

Selecione em **Devoluções** o recebimento ou a expedição, informe a quantidade, o motivo e o vencimento do estorno. Mercadoria devolvida pelo cliente retorna ao depósito e gera um valor a pagar. A devolução ao fornecedor consome estoque disponível e gera um valor a receber. **Financeiro** mostra o título original e o estorno em linhas próprias. A baixa do estorno usa a conta selecionada e permite conciliação. O resumo comercial por período apresenta valores brutos das entregas.

## Área de trabalho e recuperação

O painel agrupa os atalhos em **Cadastros**, **Compras e vendas**, **Estoque**, **Financeiro e fiscal** e **Sistema**. Os botões abrem diretamente a aba correspondente. Use **Tab** para percorrer as ações e **Enter** para abrir o módulo. O acesso a Usuários é exclusivo de administradores.

Execute `./SQL/Backup-ERP.ps1 -Pasta 'D:\Backups'` com uma pasta existente e privada. O script imprime o caminho de um novo arquivo `.bak` verificado por checksum. Para ensaiar a recuperação, execute `./SQL/Backup-ERP.ps1 -RestaurarArquivo 'D:\Backups\arquivo.bak'`. O resultado é o nome de uma base separada, conferida com `DBCC CHECKDB`. No ensaio de recuperação, valide usuários, produtos, estoque e financeiro da cópia antes de decidir uma eventual substituição da base operacional. O backup contém os dados da empresa e os hashes das contas.

## Cotações e aprovação

Em **Operações → Cotações**, abra a solicitação e registre o preço de cada fornecedor. Em **Propostas**, compare os totais e escolha a oferta que gerará a ordem de compra. Na empresa fictícia, pedidos e ordens a partir de R$ 10.000,00 exigem aprovação administrativa antes da reserva ou do atendimento. O administrador confirma o documento e o valor em **Aprovações**.

## Empresas e filiais

Cadastre a empresa e a filial nos atalhos da área de trabalho. Em **Depósitos**, selecione a filial ao criar um local de estoque. Os seletores de depósito mostram empresa, filial e depósito para pedidos, ordens, cotações, inventário e transferências. A migração associa os depósitos anteriores à matriz fictícia em Vitória–ES.

## Relatórios operacionais

Em **Relatórios**, selecione estoque atual, abaixo do mínimo, compras a receber, compras e vendas, vendas brutas por cliente ou fluxo por vencimento. Os relatórios por período aplicam as datas escolhidas. Os relatórios de estoque identificam a empresa, filial, depósito e unidade. **Exportar CSV** consulta novamente os dados com os filtros ativos.

## Parcelamento

Em **Condições de pagamento**, defina a quantidade de parcelas e o intervalo em dias. Em **Financeiro**, escolha um título de pedido aberto e confirme **Parcelar pedido**. A primeira parcela conserva o vencimento original e a última recebe a diferença de centavos. Cada baixa movimenta a conta escolhida e pode ser conciliada individualmente.

## Centros de custo

Em **Centros de custo**, crie os centros da empresa. Em **Financeiro**, selecione um título e use **Classificar pedido**. As parcelas e devoluções acompanham a classificação do pedido. O histórico das classificações é preservado. O relatório **Movimento por centro** agrupa os valores a pagar e a receber pelo vencimento, inclusive os sem classificação.

## Teste de concorrência

O teste de integração abre duas conexões independentes no LocalDB e tenta baixar o mesmo título enquanto a primeira transação está aberta. Ele verifica que o caixa contém um único lançamento. O teste de instalação, conexão e operação simultânea em dois PCs Windows permanece pendente de infraestrutura.

## Margem por produto

Em **Relatórios → Margem por produto**, selecione o período. A receita inclui vendas expedidas e desconta devoluções no período em que ocorreram. A margem comercial estimada usa como custo o preço unitário líquido da última compra recebida no mesmo depósito antes da expedição. A devolução reaproveita essa referência. Quando falta histórico de compra, o produto permanece no relatório com o custo e a margem em branco. O cálculo não inclui frete, tributos ou despesas administrativas.

## Transportadoras e entregas

Cadastre a transportadora e abra **Entregas**. Escolha a venda expedida, a transportadora e a referência de rastreio. O despacho registra a quantidade expedida que ainda não foi devolvida. Ao receber a confirmação do destinatário, selecione a remessa e informe quem recebeu. Os horários de despacho e entrega ficam registrados em UTC. Esses registros acompanham a logística da venda e preservam os saldos e títulos já lançados na expedição.

## Executar

1. No PowerShell do seu usuário Windows, execute `.\SQL\Configurar-LocalDB.ps1` a partir da pasta desta versão. O script cria ou atualiza o banco `SistemaLogin` da instância `(localdb)\MSSQLLocalDB`.
2. Abra [Loader Completo.slnx](Loader%20Completo.slnx) no Visual Studio Community e pressione **F5**. O projeto requer o SDK e o Targeting Pack do .NET Framework 4.8.
3. Se for uma base nova, use a tela de cadastro para criar a conta inicial com uma senha de 15 a 128 caracteres. Execute `.\SQL\Configurar-LocalDB.ps1 -AdministradorInicial SEU_USUARIO` com o mesmo usuário Windows para promover a conta indicada quando a base ainda não tem administrador. Entre pelo aplicativo e use **Operações → Usuários** para autorizar as outras contas.

## Classificar produtos

Em **Operações → Categorias e unidades**, cadastre uma categoria ou informe nome e sigla de uma unidade. Em **Produtos**, escolha ambas ao cadastrar ou editar o item. Os produtos anteriores recebem a categoria Geral e a unidade UN. Confirme essas classificações antes de usar os saldos migrados. Um produto com pedido ou registro de estoque mantém a unidade original para preservar o significado das quantidades.

## Contar um produto

1. Entre em **Área de trabalho → Operações → Inventário**. Escolha o produto e o depósito e clique em **Abrir contagem**. Só pode haver uma contagem aberta para a mesma combinação.
2. Conte todas as unidades físicas daquele produto no depósito, inclusive as reservadas. Selecione a linha aberta e clique em **Informar contagem**. Digite a quantidade, inclusive zero se o depósito estiver vazio para esse produto.
3. Clique em **Conciliar estoque** e confira o produto, o depósito, a quantidade e a diferença na confirmação. A grade guarda o saldo inicial e o resultado. Quando há diferença, a aba **Movimentações** identifica o ajuste pelo número do inventário.

Uma compra, expedição, reserva, transferência, ajuste ou alteração do mínimo que atualize esse saldo durante a contagem exige cancelar e abrir uma nova contagem. Isso protege as operações registradas enquanto o operador conta. O sistema também impede que a quantidade física fique abaixo da reserva. Cancelar a contagem preserva o saldo. O inventário mantém os títulos financeiros e registra abertura, conciliação e cancelamento na auditoria.

Para repetir os testes com dados fictícios, compile primeiro a solução em **Release**. Em seguida, execute `.\testes\Testar-Inventario.ps1` no PowerShell. O script cria uma base temporária na instância LocalDB e a remove ao final.

## Regras implementadas

- Contas novas aguardam autorização. O perfil `usuario` é de consulta, o `operador` executa as rotinas de negócio e o `administrador` também administra os perfis. A gravação e a consulta revalidam o perfil no banco.
- Senhas novas usam PBKDF2-SHA256 com salt individual. A senha anterior da v0.1.0 é substituída por hash no primeiro login válido ou ao provisionar essa conta como administrador inicial. Cinco erros bloqueiam a conta por 15 minutos. Use a versão nova para entrar depois da migração.
- Cadastre clientes e fornecedores em **Operações**. A compra exige um fornecedor e a venda exige um cliente.
- O recebimento de compra aumenta o saldo e gera um título a pagar. A reserva de venda diminui a disponibilidade. A expedição dá baixa no saldo e na reserva e gera um título a receber.
- O cancelamento só está disponível antes da conclusão. Se houver reserva, o cancelamento devolve a disponibilidade. Em pedidos concluídos, use **Devoluções**.
- A aba **Estoque** mostra o saldo, a reserva e o disponível. Em **Financeiro**, selecione o título para dar baixa. O banco impede a repetição do recebimento, da expedição e da baixa.
- Em **Depósitos**, cadastre depósitos com nomes únicos. Em **Estoque**, selecione o produto e o depósito. Para um ajuste, escolha entrada ou saída, informe a quantidade e o motivo e clique em **Registrar movimento**. Para uma transferência, indique também o destino.
- Saídas e transferências usam apenas o saldo disponível, calculado como saldo menos reserva. A transferência grava a saída da origem e a entrada no destino na mesma transação. Ajustes e transferências não geram títulos financeiros.
- Para acompanhar mínimos, selecione o produto e o depósito, digite a quantidade mínima e clique em **Salvar mínimo**. O alerta usa o saldo disponível. Use **Somente abaixo do mínimo** para filtrar a grade.
- **Movimentações** reúne o histórico de pedidos, ajustes e transferências. **Relatórios** filtra pelo período de conclusão em UTC, soma compras e vendas e exporta os totais em CSV.
- As gravações de negócio, as mudanças de perfil e as tentativas de acesso a contas conhecidas têm trilha de auditoria. A gravação de negócio e a auditoria são confirmadas na mesma transação.

## Escopo do ambiente

O LocalDB é a base de desenvolvimento e opera com a identidade Windows do usuário. Num ambiente compartilhado, a aplicação precisa de um serviço intermediário com identidade própria e banco com privilégios mínimos. O proprietário da instância conserva os privilégios do SQL Server. As senhas legadas da v0.1.0 devem ser trocadas ou migradas antes de uma implantação real.

Consulte o [roteiro do ERP](../ROTEIRO.md) para as próximas entregas.
