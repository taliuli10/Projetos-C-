using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly ComboBox produtoInventario = NovaLista();
        private readonly ComboBox depositoInventario = NovaLista();
        private readonly DataGridView inventarios = NovaGrade();

        private void AdicionarAbaInventario()
        {
            var campos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Enabled = sessao.PodeOperar };
            AdicionarCampo(campos, "Produto para nova contagem", produtoInventario);
            AdicionarCampo(campos, "Depósito para nova contagem", depositoInventario);
            AdicionarAba("Inventário", inventarios, campos, Botao("Abrir contagem", AbrirInventario),
                Botao("Informar contagem", ConciliarInventario), Botao("Cancelar contagem", CancelarInventario));
        }

        private void RecarregarInventario()
        {
            CarregarLista(produtoInventario, "SELECT Id, Codigo + ' - ' + Nome + ' (' + Unidade + ')' AS Nome FROM dbo.Produtos ORDER BY Nome");
            CarregarLista(depositoInventario, "SELECT Id, Nome FROM dbo.LocaisOperacionais ORDER BY Nome");
            inventarios.DataSource = Consultar(@"SELECT i.Id, p.Codigo AS Código, p.Nome AS Produto, d.Nome AS Depósito, p.Unidade,
                i.Situacao AS Situação, i.SaldoInicial AS Inicial, i.Contado, i.Contado-i.SaldoInicial AS Diferença,
                i.AbertoEm AS [Abertura (UTC)], i.EncerradoEm AS [Encerramento (UTC)]
                FROM dbo.Inventarios i JOIN dbo.Produtos p ON p.Id=i.ProdutoId JOIN dbo.Depositos d ON d.Id=i.DepositoId
                ORDER BY CASE WHEN i.Situacao='Aberto' THEN 0 ELSE 1 END,i.Id DESC");
        }

        private void AbrirInventario()
        {
            if (!(produtoInventario.SelectedValue is int produtoId) || !(depositoInventario.SelectedValue is int depositoId))
                throw new InvalidOperationException("Selecione o produto e o depósito da nova contagem.");
            Gravar("inventario.abrir", command =>
            {
                command.CommandText = "EXEC dbo.AbrirInventario @produto,@deposito";
                command.Parameters.Add("@produto", SqlDbType.Int).Value = produtoId;
                command.Parameters.Add("@deposito", SqlDbType.Int).Value = depositoId;
                return (int)command.ExecuteScalar();
            });
        }

        private DataRowView InventarioAberto()
        {
            var linha = inventarios.CurrentRow?.DataBoundItem as DataRowView;
            if (linha == null || (string)linha["Situação"] != "Aberto")
                throw new InvalidOperationException("Selecione uma contagem aberta na lista.");
            return linha;
        }

        private void ConciliarInventario()
        {
            var linha = InventarioAberto();
            int id = (int)linha["Id"];
            using (var janela = new Form { Text = $"Contagem física nº {id}", BackColor = BackColor,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink })
            {
                var painel = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown,
                    WrapContents = false, Padding = new Padding(16) };
                var quantidade = NovoCampoEstoque();
                var confirmar = new Button { Text = "Conciliar estoque", AutoSize = true, DialogResult = DialogResult.OK };
                var voltar = new Button { Text = "Voltar", AutoSize = true, DialogResult = DialogResult.Cancel };
                painel.Controls.Add(new Label { Text = $"{linha["Código"]} · {linha["Produto"]} | {linha["Depósito"]}",
                    AutoSize = true, MaximumSize = new Size(440, 0) });
                AdicionarCampo(painel, $"Quantidade física total em {linha["Unidade"]} (inclua as reservas)", quantidade);
                var acoes = new FlowLayoutPanel { AutoSize = true };
                acoes.Controls.AddRange(new Control[] { confirmar, voltar });
                painel.Controls.Add(acoes);
                janela.Controls.Add(painel);
                janela.CancelButton = voltar;
                if (janela.ShowDialog(this) != DialogResult.OK) return;

                decimal total = quantidade.Value;
                decimal inicial = (decimal)linha["Inicial"];
                if (MessageBox.Show(this, $"Confirmar o total físico de {total:0.###} para {linha["Produto"]} " +
                    $"em {linha["Depósito"]}?\nSaldo na abertura: {inicial:0.###}. Diferença: {total-inicial:+0.###;-0.###;0}.",
                    janela.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                Gravar("inventario.conciliar", command =>
                {
                    command.CommandText = "EXEC dbo.ConciliarInventario @id,@contado";
                    command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                    AdicionarQuantidade(command, "@contado", total);
                    command.ExecuteNonQuery();
                    return id;
                });
            }
        }

        private void CancelarInventario()
        {
            var linha = InventarioAberto();
            int id = (int)linha["Id"];
            if (MessageBox.Show(this, $"Cancelar a contagem nº {id} de {linha["Produto"]} em {linha["Depósito"]}?",
                Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Gravar("inventario.cancelar", command =>
            {
                command.CommandText = "EXEC dbo.CancelarInventario @id";
                command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                command.ExecuteNonQuery();
                return id;
            });
        }
    }
}
