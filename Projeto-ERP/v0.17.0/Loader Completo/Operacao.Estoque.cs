using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private enum TipoMovimentacao { Entrada, Saida, Transferencia }

        private readonly ComboBox tipoEstoque = NovaLista();
        private readonly ComboBox produtoEstoque = NovaLista();
        private readonly ComboBox depositoEstoque = NovaLista();
        private readonly ComboBox destinoEstoque = NovaLista();
        private readonly NumericUpDown quantidadeEstoque = NovoCampoEstoque();
        private readonly NumericUpDown minimoEstoque = NovoCampoEstoque();
        private readonly TextBox motivoEstoque = new TextBox { Width = 240, MaxLength = 200 };
        private readonly CheckBox abaixoMinimo = new CheckBox { Text = "Somente abaixo do mínimo", AutoSize = true };
        private readonly DataGridView gradeDepositos = NovaGrade();
        private readonly TextBox nomeDeposito = new TextBox { Width = 240, MaxLength = 80 };
        private Tuple<int, int?, int?, decimal, string> ultimaMovimentacao;
        private Guid solicitacaoEstoque;

        private static NumericUpDown NovoCampoEstoque()
        {
            return new NumericUpDown { DecimalPlaces = 3, Maximum = 999999999.999M, Width = 110 };
        }

        private void AdicionarAbasEstoque()
        {
            tipoEstoque.Items.AddRange(new[] { "Entrada por ajuste", "Saída por ajuste", "Transferência" });
            tipoEstoque.SelectedIndex = 0;
            destinoEstoque.Enabled = false;
            tipoEstoque.SelectedIndexChanged += (sender, args) =>
                destinoEstoque.Enabled = tipoEstoque.SelectedIndex == (int)TipoMovimentacao.Transferencia;

            var campos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Enabled = sessao.PodeOperar };
            AdicionarCampo(campos, "Produto", produtoEstoque);
            AdicionarCampo(campos, "Depósito / origem", depositoEstoque);
            AdicionarCampo(campos, "Operação", tipoEstoque);
            AdicionarCampo(campos, "Destino (transferência)", destinoEstoque);
            AdicionarCampo(campos, "Quantidade a mover", quantidadeEstoque);
            AdicionarCampo(campos, "Motivo", motivoEstoque);
            AdicionarCampo(campos, "Estoque mínimo", minimoEstoque);

            var acoes = AdicionarAba("Estoque", estoque, campos, Botao("Registrar movimento", GravarMovimentoEstoque),
                Botao("Salvar mínimo", GravarMinimoEstoque));
            acoes.Controls.Add(abaixoMinimo);
            abaixoMinimo.CheckedChanged += (sender, args) => Executar(CarregarSaldos);

            var camposDeposito = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Enabled = sessao.PodeOperar };
            AdicionarCampo(camposDeposito, "Filial responsável", filialDeposito);
            AdicionarCampo(camposDeposito, "Nome do depósito", nomeDeposito);
            AdicionarAba("Depósitos", gradeDepositos, camposDeposito, Botao("Cadastrar depósito", CriarDeposito));
            AdicionarAba("Movimentações", movimentos, null);
        }

        private void RecarregarEstoque()
        {
            const string consultaDepositos = "SELECT Id, Nome FROM dbo.LocaisOperacionais ORDER BY Nome";
            CarregarLista(produtoEstoque, "SELECT Id, Codigo + ' - ' + Nome + ' (' + Unidade + ')' AS Nome FROM dbo.Produtos ORDER BY Nome");
            CarregarLista(depositoEstoque, consultaDepositos);
            CarregarLista(destinoEstoque, consultaDepositos);
            gradeDepositos.DataSource = Consultar("SELECT Id,Empresa,Filial,Deposito AS Depósito,Municipio AS Município,UF FROM dbo.LocaisOperacionais ORDER BY Nome");
            CarregarSaldos();
            movimentos.DataSource = Consultar(@"
SELECT m.DataUtc AS [Data (UTC)], CASE pe.Tipo WHEN 'C' THEN N'Recebimento' ELSE N'Expedição' END AS Operação,
       pe.Id AS Pedido, p.Codigo AS Código, p.Nome AS Produto,
       CASE WHEN pe.Tipo='V' THEN d.Nome END AS Origem, CASE WHEN pe.Tipo='C' THEN d.Nome END AS Destino,
       ABS(m.Quantidade) AS Quantidade, CAST(NULL AS nvarchar(200)) AS Motivo
FROM dbo.Movimentos m JOIN dbo.Pedidos pe ON pe.Id=m.PedidoId
JOIN dbo.Produtos p ON p.Id=pe.ProdutoId JOIN dbo.Depositos d ON d.Id=pe.DepositoId
UNION ALL
SELECT m.DataUtc, CASE WHEN m.OrigemId IS NULL THEN N'Ajuste de entrada'
                       WHEN m.DestinoId IS NULL THEN N'Ajuste de saída' ELSE N'Transferência' END,
       NULL, p.Codigo, p.Nome, o.Nome, d.Nome, m.Quantidade, m.Motivo
FROM dbo.MovimentosEstoque m JOIN dbo.Produtos p ON p.Id=m.ProdutoId
LEFT JOIN dbo.Depositos o ON o.Id=m.OrigemId LEFT JOIN dbo.Depositos d ON d.Id=m.DestinoId
ORDER BY [Data (UTC)] DESC;");
        }

        private void CarregarSaldos()
        {
            estoque.DataSource = Consultar(@"
SELECT p.Codigo AS Código, p.Nome AS Produto, d.Nome AS Depósito,
       p.Unidade, e.Saldo, e.Reservado, e.Saldo-e.Reservado AS Disponível, e.Minimo AS Mínimo,
       CASE WHEN e.Saldo-e.Reservado<e.Minimo THEN N'Abaixo do mínimo' ELSE N'Normal' END AS Situação
FROM dbo.Estoque e JOIN dbo.Produtos p ON p.Id=e.ProdutoId JOIN dbo.Depositos d ON d.Id=e.DepositoId
WHERE @filtrar=0 OR e.Saldo-e.Reservado<e.Minimo ORDER BY p.Nome,d.Nome;",
                configurar: command => command.Parameters.Add("@filtrar", SqlDbType.Bit).Value = abaixoMinimo.Checked);
        }

        private void CriarDeposito()
        {
            string nomeNovo = nomeDeposito.Text.Trim();
            if (nomeNovo.Length == 0)
                throw new InvalidOperationException("Informe o nome do depósito.");
            try
            {
                Gravar("deposito.criar", command =>
                {
                    if (!(filialDeposito.SelectedValue is int filial)) throw new InvalidOperationException("Selecione a filial.");
                    command.Parameters.Add("@filial", SqlDbType.Int).Value = filial;
                    command.CommandText = "INSERT dbo.Depositos(Nome,FilialId) OUTPUT inserted.Id VALUES(@nome,@filial);";
                    command.Parameters.Add("@nome", SqlDbType.NVarChar, 80).Value = nomeNovo;
                    return (int)command.ExecuteScalar();
                });
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                throw new InvalidOperationException("Já existe um depósito com esse nome.");
            }
            nomeDeposito.Clear();
        }

        private int SelecionarProdutoEstoque()
        {
            if (!(produtoEstoque.SelectedValue is int id))
                throw new InvalidOperationException("Selecione um produto.");
            return id;
        }

        private int SelecionarDepositoEstoque()
        {
            if (!(depositoEstoque.SelectedValue is int id))
                throw new InvalidOperationException("Selecione o depósito.");
            return id;
        }

        private void GravarMovimentoEstoque()
        {
            int produtoId = SelecionarProdutoEstoque();
            int depositoId = SelecionarDepositoEstoque();
            var tipoMovimento = (TipoMovimentacao)tipoEstoque.SelectedIndex;
            int? origemId = tipoMovimento == TipoMovimentacao.Entrada ? (int?)null : depositoId;
            int? destinoId = tipoMovimento == TipoMovimentacao.Entrada ? depositoId : (int?)null;
            if (tipoMovimento == TipoMovimentacao.Transferencia)
            {
                if (!(destinoEstoque.SelectedValue is int selecionado) || selecionado == depositoId)
                    throw new InvalidOperationException("Selecione um depósito de destino diferente da origem.");
                destinoId = selecionado;
            }

            decimal valor = quantidadeEstoque.Value;
            string motivo = motivoEstoque.Text.Trim();
            if (valor <= 0 || motivo.Length == 0)
                throw new InvalidOperationException("Informe quantidade positiva e motivo.");
            var dados = Tuple.Create(produtoId, origemId, destinoId, valor, motivo);
            if (!dados.Equals(ultimaMovimentacao))
            {
                ultimaMovimentacao = dados;
                solicitacaoEstoque = Guid.NewGuid();
            }

            Gravar("estoque.movimentar", command =>
            {
                command.CommandType = CommandType.StoredProcedure;
                command.CommandText = "dbo.MovimentarEstoque";
                command.Parameters.Add("@solicitacao", SqlDbType.UniqueIdentifier).Value = solicitacaoEstoque;
                command.Parameters.Add("@produto", SqlDbType.Int).Value = produtoId;
                command.Parameters.Add("@origem", SqlDbType.Int).Value = (object)origemId ?? DBNull.Value;
                command.Parameters.Add("@destino", SqlDbType.Int).Value = (object)destinoId ?? DBNull.Value;
                AdicionarQuantidade(command, "@quantidade", valor);
                command.Parameters.Add("@motivo", SqlDbType.NVarChar, 200).Value = motivo;
                return command.ExecuteScalar() as int?;
            });
            ultimaMovimentacao = null;
            quantidadeEstoque.Value = 0;
            motivoEstoque.Clear();
        }

        private void GravarMinimoEstoque()
        {
            int produtoId = SelecionarProdutoEstoque();
            int depositoId = SelecionarDepositoEstoque();
            Gravar("estoque.minimo", command =>
            {
                command.CommandType = CommandType.StoredProcedure;
                command.CommandText = "dbo.DefinirMinimoEstoque";
                command.Parameters.Add("@produto", SqlDbType.Int).Value = produtoId;
                command.Parameters.Add("@deposito", SqlDbType.Int).Value = depositoId;
                AdicionarQuantidade(command, "@minimo", minimoEstoque.Value);
                command.ExecuteNonQuery();
                return produtoId;
            });
        }

        private static void AdicionarQuantidade(SqlCommand command, string nome, decimal valor)
        {
            var parametro = command.Parameters.Add(nome, SqlDbType.Decimal);
            parametro.Precision = 12;
            parametro.Scale = 3;
            parametro.Value = valor;
        }
    }
}
