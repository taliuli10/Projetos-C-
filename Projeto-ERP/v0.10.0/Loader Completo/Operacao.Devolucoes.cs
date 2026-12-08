using System;
using System.Data;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly ComboBox entregaDevolucao = NovaLista();
        private readonly NumericUpDown qtdDevolucao = NovoCampoEstoque();
        private readonly TextBox motivoDevolucao = new TextBox { Width=180,MaxLength=200 };
        private readonly DateTimePicker venceDevolucao = new DateTimePicker { Format=DateTimePickerFormat.Short,Width=105 };
        private readonly DataGridView devolucoes = NovaGrade();
        private Guid chaveDevolucao;
        private Tuple<int,decimal,string,DateTime> ultimaDevolucao;

        private void AdicionarDevolucoes()
        {
            var campos = new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Enabled=sessao.PodeOperar };
            entregaDevolucao.Width=340;
            AdicionarCampo(campos,"Recebimento ou expedição",entregaDevolucao);
            AdicionarCampo(campos,"Quantidade a devolver",qtdDevolucao);
            AdicionarCampo(campos,"Motivo",motivoDevolucao);
            AdicionarCampo(campos,"Vencimento do estorno",venceDevolucao);
            AdicionarAba("Devoluções",devolucoes,campos,Botao("Registrar devolução",DevolverEntrega));
        }

        private void CarregarDevolucoes()
        {
            CarregarLista(entregaDevolucao,@"SELECT p.Id,CONCAT('#',p.Id,CASE p.Tipo WHEN 'V' THEN N' Venda ' ELSE N' Compra ' END,
                a.Nome,' | ',pr.Nome,' | ',p.Quantidade-COALESCE(SUM(d.Quantidade),0),' ',pr.Unidade) AS Nome
                FROM dbo.Pedidos p JOIN dbo.Parceiros a ON a.Id=p.ParceiroId JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId
                LEFT JOIN dbo.Devolucoes d ON d.PedidoId=p.Id WHERE p.Situacao='concluido'
                GROUP BY p.Id,p.Tipo,a.Nome,pr.Nome,pr.Unidade,p.Quantidade HAVING p.Quantidade>COALESCE(SUM(d.Quantidade),0) ORDER BY p.Id DESC");
            devolucoes.DataSource=Consultar(@"SELECT d.Id,d.PedidoId AS Pedido,pr.Nome AS Produto,d.Quantidade,pr.Unidade,
                d.Valor,d.Motivo,d.Vencimento,d.CriadoEm AS [Registro (UTC)], d.BaixadoEm AS [Baixa (UTC)]
                FROM dbo.Devolucoes d JOIN dbo.Pedidos p ON p.Id=d.PedidoId JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId ORDER BY d.Id DESC");
        }

        private void DevolverEntrega()
        {
            string motivo=motivoDevolucao.Text.Trim();
            decimal qtd=qtdDevolucao.Value;
            if (!(entregaDevolucao.SelectedValue is int pedido) || qtd<=0 || motivo.Length==0)
                throw new InvalidOperationException("Selecione uma entrega e informe a quantidade e o motivo.");
            if (MessageBox.Show(this,$"Registrar a devolução de {qtd:0.###} do pedido {pedido} e o título de estorno?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            var dados=Tuple.Create(pedido,qtd,motivo,venceDevolucao.Value.Date);
            if (!dados.Equals(ultimaDevolucao)) { chaveDevolucao=Guid.NewGuid(); ultimaDevolucao=dados; }
            Gravar("devolucao.registrar",c=>
            {
                c.CommandText="EXEC dbo.DevolverPedido @pedido,@qtd,@motivo,@vencimento,@chave";
                c.Parameters.Add("@pedido",SqlDbType.Int).Value=pedido;
                AdicionarQuantidade(c,"@qtd",qtd);
                c.Parameters.Add("@motivo",SqlDbType.NVarChar,200).Value=motivo;
                c.Parameters.Add("@vencimento",SqlDbType.Date).Value=dados.Item4;
                c.Parameters.Add("@chave",SqlDbType.UniqueIdentifier).Value=chaveDevolucao;
                return c.ExecuteScalar() as int?;
            });
            ultimaDevolucao=null;
            qtdDevolucao.Value=0;
            motivoDevolucao.Clear();
        }
    }
}
