using System;
using System.Data;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly ComboBox produtoCotado=NovaLista(), depositoCotado=NovaLista(), fornecedorCotado=NovaLista();
        private readonly NumericUpDown quantidadeCotada=NovoCampoEstoque();
        private readonly NumericUpDown precoProposto=new NumericUpDown { DecimalPlaces=2,Maximum=9999999999.99M };
        private readonly DateTimePicker venceCotacao=new DateTimePicker { Format=DateTimePickerFormat.Short };
        private readonly DataGridView cotacoes=NovaGrade(), propostas=NovaGrade(), aprovacoes=NovaGrade();

        private void AdicionarCotacoes()
        {
            var campos=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Enabled=sessao.PodeOperar };
            AdicionarCampo(campos,"Produto solicitado",produtoCotado);
            AdicionarCampo(campos,"Quantidade",quantidadeCotada);
            AdicionarCampo(campos,"Depósito",depositoCotado);
            AdicionarCampo(campos,"Vencimento da compra",venceCotacao);
            AdicionarCampo(campos,"Fornecedor da proposta",fornecedorCotado);
            AdicionarCampo(campos,"Preço unitário proposto",precoProposto);
            AdicionarAba("Cotações",cotacoes,campos,Botao("Abrir cotação",AbrirCotacao),Botao("Registrar proposta na selecionada",RegistrarProposta));
            AdicionarAba("Propostas",propostas,null,Botao("Comprar pela proposta",ComprarProposta));
            AdicionarAba("Aprovações",aprovacoes,null);
            if(sessao.Perfil=="administrador")
                ((FlowLayoutPanel)aprovacoes.Parent.Controls[1]).Controls.Add(Botao("Aprovar selecionado",AprovarDocumento));
        }

        private void CarregarCotacoes()
        {
            CarregarLista(produtoCotado,"SELECT Id,Codigo+' - '+Nome+' ('+Unidade+')' AS Nome FROM dbo.Produtos ORDER BY Nome");
            CarregarLista(depositoCotado,"SELECT Id,Nome FROM dbo.LocaisOperacionais ORDER BY Nome");
            CarregarLista(fornecedorCotado,"SELECT Id,Nome FROM dbo.Parceiros WHERE Fornecedor=1 ORDER BY Nome");
            cotacoes.DataSource=Consultar(@"SELECT c.Id,p.Nome AS Produto,c.Unidade,c.Quantidade,d.Nome AS Depósito,c.Vencimento,c.OrdemId AS Ordem
                FROM dbo.Cotacoes c JOIN dbo.Produtos p ON p.Id=c.ProdutoId JOIN dbo.Depositos d ON d.Id=c.DepositoId ORDER BY c.Id DESC");
            propostas.DataSource=Consultar(@"SELECT p.Id,c.Id AS Cotação,a.Nome AS Fornecedor,r.Nome AS Produto,c.Quantidade,p.Preco AS Preço,
                ROUND(c.Quantidade*p.Preco,2) AS Total,c.OrdemId AS Ordem FROM dbo.Propostas p JOIN dbo.Cotacoes c ON c.Id=p.CotacaoId
                JOIN dbo.Produtos r ON r.Id=c.ProdutoId JOIN dbo.Parceiros a ON a.Id=p.FornecedorId ORDER BY c.Id DESC,p.Preco");
            aprovacoes.DataSource=Consultar(@"SELECT d.Id,CASE d.Origem WHEN 'O' THEN 'Ordem' ELSE 'Pedido' END AS Origem,d.Valor,l.Limite
                FROM dbo.DocumentosParaAlcada d CROSS JOIN dbo.Alcada l WHERE d.Valor>=l.Limite AND NOT EXISTS(
                SELECT 1 FROM dbo.Aprovacoes a WHERE a.Origem=d.Origem AND a.Referencia=d.Id AND a.Valor=d.Valor) ORDER BY d.Id");
        }

        private void AbrirCotacao()
        {
            if (!(produtoCotado.SelectedValue is int produtoId) || !(depositoCotado.SelectedValue is int depositoId) || quantidadeCotada.Value<=0)
                throw new InvalidOperationException("Selecione produto, depósito e quantidade positiva.");
            Gravar("cotacao.abrir",c=>{
                c.CommandText=@"INSERT dbo.Cotacoes(ProdutoId,DepositoId,Quantidade,Unidade,Vencimento) OUTPUT inserted.Id
                    SELECT Id,@dep,@q,Unidade,@v FROM dbo.Produtos WHERE Id=@p";
                c.Parameters.Add("@dep",SqlDbType.Int).Value=depositoId;
                c.Parameters.Add("@p",SqlDbType.Int).Value=produtoId;
                c.Parameters.Add("@v",SqlDbType.Date).Value=venceCotacao.Value.Date;
                AdicionarQuantidade(c,"@q",quantidadeCotada.Value);
                return (int)c.ExecuteScalar();
            });
        }

        private void RegistrarProposta()
        {
            int id=Selecionado(cotacoes);
            if (!(fornecedorCotado.SelectedValue is int fornecedorId)) throw new InvalidOperationException("Selecione o fornecedor.");
            Gravar("cotacao.proposta",c=>{
                c.CommandText="EXEC dbo.RegistrarProposta @id,@f,@valor";
                c.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Parameters.Add("@f",SqlDbType.Int).Value=fornecedorId;
                var valor=c.Parameters.Add("@valor",SqlDbType.Decimal);
                valor.Precision=12;
                valor.Scale=2;
                valor.Value=precoProposto.Value;
                return (int)c.ExecuteScalar();
            });
        }

        private void ComprarProposta()
        {
            int id=Selecionado(propostas);
            if(MessageBox.Show(this,$"Gerar ordem de compra pela proposta {id}?",Text,MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("cotacao.comprar",c=>{
                c.CommandText="EXEC dbo.ConverterProposta @id";
                c.Parameters.Add("@id",SqlDbType.Int).Value=id;
                return (int)c.ExecuteScalar();
            });
        }

        private void AprovarDocumento()
        {
            int id=Selecionado(aprovacoes);
            var linha=(DataRowView)aprovacoes.CurrentRow.DataBoundItem;
            string origem=(string)linha["Origem"];
            if(MessageBox.Show(this,$"Aprovar {origem} {id} no valor de {linha["Valor"]:N2}?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("alcada.aprovar",c=>{
                c.CommandText="EXEC dbo.AprovarDocumento @origem,@id,@usuario";
                c.Parameters.Add("@origem",SqlDbType.Char,1).Value=origem=="Ordem"?"O":"P";
                c.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Parameters.Add("@usuario",SqlDbType.Int).Value=sessao.Id;
                return (int)c.ExecuteScalar();
            });
        }
    }
}
