using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataTable carrinho = new DataTable();
        private readonly DataGridView itensNovos = NovaGrade(), ordens = NovaGrade(), itensOrdem = NovaGrade();
        private readonly ComboBox natureza = NovaLista(), parceiroOrdem = NovaLista(), localOrdem = NovaLista(), artigo = NovaLista();
        private readonly NumericUpDown qtdOrdem = NovoCampoEstoque(), qtdEntrega = NovoCampoEstoque();
        private readonly NumericUpDown precoOrdem = new NumericUpDown { DecimalPlaces=2,Maximum=9999999999.99M,Width=105 };
        private readonly NumericUpDown descontoOrdem = new NumericUpDown { DecimalPlaces=2,Maximum=100,Width=75 };
        private readonly DateTimePicker venceOrdem = new DateTimePicker { Format=DateTimePickerFormat.Short, Width=105 };
        private int? ultimoItemEntrega;
        private decimal ultimaQtdEntrega;
        private Guid chaveEntrega;

        private void AdicionarOrdens()
        {
            carrinho.Columns.Add("ProdutoId",typeof(int));
            carrinho.Columns.Add("Produto",typeof(string));
            carrinho.Columns.Add("Quantidade",typeof(decimal));
            carrinho.Columns.Add("Preço",typeof(decimal));
            carrinho.Columns.Add("Desconto (%)",typeof(decimal));
            carrinho.PrimaryKey = new[] {carrinho.Columns["ProdutoId"]};
            itensNovos.DataSource = carrinho;
            natureza.Items.AddRange(new[] {"Compra","Venda"});
            natureza.SelectedIndex=0;
            natureza.SelectedIndexChanged += (s,e) => Executar(CarregarParceiroOrdem);
            var campos = new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Enabled=sessao.PodeOperar };
            AdicionarCampo(campos,"Tipo",natureza);
            AdicionarCampo(campos,"Parceiro",parceiroOrdem);
            AdicionarCampo(campos,"Depósito",localOrdem);
            AdicionarCampo(campos,"Vencimento",venceOrdem);
            AdicionarCampo(campos,"Produto",artigo);
            AdicionarCampo(campos,"Quantidade",qtdOrdem);
            AdicionarCampo(campos,"Preço unitário",precoOrdem);
            AdicionarCampo(campos,"Desconto (%)",descontoOrdem);
            AdicionarAba("Montar ordem",itensNovos,campos,Botao("Incluir item",IncluirItem),
                Botao("Retirar item",()=>carrinho.Rows.Remove(carrinho.Rows.Find(Selecionado(itensNovos)))),
                Botao("Confirmar ordem",ConfirmarOrdem));
            AdicionarAba("Ordens",ordens,null,Botao("Consultar itens",ConsultarItensOrdem,false),
                Botao("Reservar venda",()=>AlterarOrdem("reservar")),Botao("Cancelar saldo pendente",()=>AlterarOrdem("cancelar")));
            var entrega = new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Enabled=sessao.PodeOperar };
            AdicionarCampo(entrega,"Quantidade a receber ou expedir",qtdEntrega);
            AdicionarAba("Itens da ordem",itensOrdem,entrega,Botao("Receber / expedir item",AtenderItem));
        }

        private void CarregarParceiroOrdem()
        {
            CarregarLista(parceiroOrdem,natureza.SelectedIndex==0 ? "SELECT Id,Nome FROM dbo.Parceiros WHERE Fornecedor=1 ORDER BY Nome"
                : "SELECT Id,Nome FROM dbo.Parceiros WHERE Cliente=1 ORDER BY Nome");
        }

        private int? ordemConsultada;

        private void CarregarOrdens()
        {
            CarregarParceiroOrdem();
            CarregarLista(localOrdem,"SELECT Id,Nome FROM dbo.LocaisOperacionais ORDER BY Nome");
            CarregarLista(artigo,"SELECT Id,Codigo+' - '+Nome+' ('+Unidade+')' AS Nome FROM dbo.Produtos ORDER BY Nome");
            ordens.DataSource=Consultar(@"SELECT o.Id,CASE o.Tipo WHEN 'C' THEN 'Compra' ELSE 'Venda' END AS Tipo,
                p.Nome AS Parceiro,d.Nome AS Depósito,o.Vencimento,o.Situacao AS Situação,
                SUM(ROUND(i.Quantidade*i.PrecoLiquido,2)) AS Total FROM dbo.Ordens o
                JOIN dbo.OrdemItens i ON i.OrdemId=o.Id JOIN dbo.Parceiros p ON p.Id=o.ParceiroId
                JOIN dbo.Depositos d ON d.Id=o.DepositoId GROUP BY o.Id,o.Tipo,p.Nome,d.Nome,o.Vencimento,o.Situacao ORDER BY o.Id DESC");
            CarregarItensOrdem();
        }

        private void ConsultarItensOrdem()
        {
            ordemConsultada=Selecionado(ordens);
            CarregarItensOrdem();
            abas.SelectedTab=(TabPage)itensOrdem.Parent;
        }

        private void CarregarItensOrdem()
        {
            itensOrdem.DataSource=Consultar(@"SELECT i.Id,i.OrdemId AS Ordem,p.Nome AS Produto,i.Unidade,i.Quantidade,i.Atendido,
                i.Quantidade-i.Atendido AS [Não atendido],i.Preco AS Preço,i.Desconto,i.PrecoLiquido AS [Preço líquido],o.Situacao AS Situação
                FROM dbo.OrdemItens i JOIN dbo.Produtos p ON p.Id=i.ProdutoId JOIN dbo.Ordens o ON o.Id=i.OrdemId
                WHERE i.OrdemId=@id ORDER BY i.Id",configurar:c=>c.Parameters.Add("@id",SqlDbType.Int).Value=(object)ordemConsultada??DBNull.Value);
        }

        private void IncluirItem()
        {
            if (!(artigo.SelectedValue is int id) || qtdOrdem.Value<=0 || precoOrdem.Value<=0 || descontoOrdem.Value>=100)
                throw new InvalidOperationException("Selecione um produto e informe quantidade, preço e desconto válidos.");
            if (carrinho.Rows.Contains(id)) throw new InvalidOperationException("Esse produto já está na ordem. Retire a linha para substituí-la.");
            carrinho.Rows.Add(id,artigo.Text,qtdOrdem.Value,precoOrdem.Value,descontoOrdem.Value);
        }

        private void ConfirmarOrdem()
        {
            if (!(parceiroOrdem.SelectedValue is int parceiroId) || !(localOrdem.SelectedValue is int depositoId) || carrinho.Rows.Count==0)
                throw new InvalidOperationException("Selecione o parceiro, o depósito e inclua pelo menos um item.");
            using(var dados=new DataTable())
            {
                dados.Columns.Add("ProdutoId",typeof(int));
                dados.Columns.Add("Quantidade",typeof(decimal));
                dados.Columns.Add("Preco",typeof(decimal));
                dados.Columns.Add("Desconto",typeof(decimal));
                foreach(DataRow item in carrinho.Rows) dados.Rows.Add(item[0],item[2],item[3],item[4]);
                Gravar("ordem.criar",c=>
                {
                    c.CommandText="dbo.CriarOrdem";
                    c.CommandType=CommandType.StoredProcedure;
                    c.Parameters.Add("@tipo",SqlDbType.Char,1).Value=natureza.SelectedIndex==0?"C":"V";
                    c.Parameters.Add("@parceiro",SqlDbType.Int).Value=parceiroId;
                    c.Parameters.Add("@deposito",SqlDbType.Int).Value=depositoId;
                    c.Parameters.Add("@vencimento",SqlDbType.Date).Value=venceOrdem.Value.Date;
                    var itens=c.Parameters.Add("@itens",SqlDbType.Structured);
                    itens.TypeName="dbo.ItensOrdem";
                    itens.Value=dados;
                    return (int)c.ExecuteScalar();
                });
            }
            carrinho.Clear();
            abas.SelectedTab=(TabPage)ordens.Parent;
        }

        private void AlterarOrdem(string acao)
        {
            int id=Selecionado(ordens);
            if(acao=="cancelar" && MessageBox.Show(this,$"Cancelar o saldo pendente da ordem {id}? As entregas já registradas serão preservadas.",
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("ordem."+acao,c=>
            {
                c.CommandText="EXEC dbo.AlterarOrdem @id,@acao";
                c.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Parameters.Add("@acao",SqlDbType.VarChar,12).Value=acao;
                c.ExecuteNonQuery();
                return id;
            });
        }

        private void AtenderItem()
        {
            int item=Selecionado(itensOrdem);
            decimal qtd=qtdEntrega.Value;
            if(qtd<=0) throw new InvalidOperationException("Informe uma quantidade positiva.");
            if (MessageBox.Show(this,$"Confirmar a movimentação de {qtd:0.###} para o item {item} da ordem {ordemConsultada}?",
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            if(ultimoItemEntrega!=item || ultimaQtdEntrega!=qtd)
            {
                chaveEntrega=Guid.NewGuid();
                ultimoItemEntrega=item;
                ultimaQtdEntrega=qtd;
            }
            Gravar("ordem.atender",c=>
            {
                c.CommandText="EXEC dbo.AtenderItemOrdem @item,@quantidade,@solicitacao";
                c.Parameters.Add("@item",SqlDbType.Int).Value=item;
                AdicionarQuantidade(c,"@quantidade",qtd);
                c.Parameters.Add("@solicitacao",SqlDbType.UniqueIdentifier).Value=chaveEntrega;
                return c.ExecuteScalar() as int?;
            });
            ultimoItemEntrega=null;
            qtdEntrega.Value=0;
        }
    }
}
