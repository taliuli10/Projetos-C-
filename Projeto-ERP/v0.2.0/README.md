# Projeto ERP v0.2.0

A versão integra o primeiro ciclo de compras, estoque, vendas e financeiro no aplicativo Windows Forms. Cada pedido contém um produto, um depósito e um vencimento.

## Executar

1. No PowerShell do seu usuário Windows, execute `.\SQL\Configurar-LocalDB.ps1` a partir da pasta desta versão. O script cria ou atualiza o banco `SistemaLogin` da instância `(localdb)\MSSQLLocalDB`.
2. Abra [Loader Completo.slnx](Loader%20Completo.slnx) no Visual Studio Community e pressione **F5**. O projeto requer o SDK e o Targeting Pack do .NET Framework 4.8.
3. Se for uma base nova, use a tela de cadastro para criar a conta inicial com uma senha de 15 a 128 caracteres. Execute `.\SQL\Configurar-LocalDB.ps1 -AdministradorInicial SEU_USUARIO` com o mesmo usuário Windows para promover a conta indicada quando a base ainda não tem administrador. Entre pelo aplicativo e use **Operações → Usuários** para autorizar as outras contas.

## Regras implementadas

- Contas novas aguardam autorização. O perfil `usuario` é de consulta, o `operador` executa as rotinas de negócio e o `administrador` também administra os perfis. A gravação e a consulta revalidam o perfil no banco.
- Senhas novas usam PBKDF2-SHA256 com salt individual. A senha anterior da v0.1.0 é substituída por hash no primeiro login válido ou ao provisionar essa conta como administrador inicial. Cinco erros bloqueiam a conta por 15 minutos. Use a versão nova para entrar depois da migração.
- Cadastre clientes e fornecedores em **Operações**. A compra exige um fornecedor e a venda exige um cliente.
- O recebimento de compra aumenta o saldo e gera um título a pagar. A reserva de venda diminui a disponibilidade. A expedição dá baixa no saldo e na reserva e gera um título a receber.
- O cancelamento só está disponível antes da conclusão. Se houver reserva, o cancelamento devolve a disponibilidade. Pedidos concluídos exigirão um fluxo de devolução em uma próxima entrega.
- A aba **Estoque** mostra o saldo, a reserva e o disponível. Em **Financeiro**, selecione o título para dar baixa. O banco impede a repetição do recebimento, da expedição e da baixa.
- **Movimentações** lista as entradas e saídas registradas por pedido. **Relatórios** filtra pelo período de conclusão em UTC, soma compras e vendas e exporta os totais em CSV.
- As gravações de negócio, as mudanças de perfil e as tentativas de acesso a contas conhecidas têm trilha de auditoria. A gravação de negócio e a auditoria são confirmadas na mesma transação.

## Escopo do ambiente

O LocalDB é a base de desenvolvimento e opera com a identidade Windows do usuário. Num ambiente compartilhado, a aplicação precisa de um serviço intermediário com identidade própria e banco com privilégios mínimos. Os perfis da aplicação não restringem consultas SQL feitas diretamente pelo proprietário da instância. As senhas legadas da v0.1.0 devem ser trocadas ou migradas antes de uma implantação real.

Consulte o [roteiro do ERP](../ROTEIRO.md) para as próximas entregas.
