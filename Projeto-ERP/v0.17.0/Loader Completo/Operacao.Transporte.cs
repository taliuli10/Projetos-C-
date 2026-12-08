using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataGridView transportadoras = NovaGrade(), remessas = NovaGrade();
        private readonly ComboBox vendaRemessa = NovaLista(), transportadoraRemessa = NovaLista();
        private readonly TextBox nomeTransportadora = new TextBox { Width=220, MaxLength=120 };
        private readonly TextBox rastreio = new TextBox { Width=145, MaxLength=80 };
        private readonly TextBox recebedor = new TextBox { Width=160, MaxLength=120 };

        private void AdicionarTransporte()
        {
            var cadastro = new FlowLayoutPanel { AutoSize=true, Dock=DockStyle.Top, Enabled=sessao.PodeOperar };
            AdicionarCampo(cadastro,"Nome da transportadora",nomeTransportadora);
            AdicionarAba("Transportadoras",transportadoras,cadastro,Botao("Cadastrar",CadastrarTransportadora));
            var campos = new FlowLayoutPanel { AutoSize=true, Dock=DockStyle.Top, Enabled=sessao.PodeOperar };
            vendaRemessa.Width=250;
            AdicionarCampo(campos,"Venda expedida",vendaRemessa);
            AdicionarCampo(campos,"Transportadora",transportadoraRemessa);
            AdicionarCampo(campos,"Referência de rastreio",rastreio);
            AdicionarCampo(campos,"Nome de quem recebeu",recebedor);
            AdicionarAba("Entregas",remessas,campos,Botao("Registrar despacho",DespacharVenda),Botao("Confirmar entrega selecionada",ConfirmarEntrega));
        }

        private void CarregarTransporte()
        {
            const string lista = "SELECT Id,Nome FROM dbo.Transportadoras ORDER BY Nome";
            transportadoras.DataSource=Consultar(lista);
            CarregarLista(transportadoraRemessa,lista);
            CarregarLista(vendaRemessa,@"SELECT p.Id,CONCAT('#',p.Id,' | ',a.Nome,' | ',pr.Nome,' | ',p.Quantidade-COALESCE(d.Devolvido,0),' ',pr.Unidade) AS Nome
                FROM dbo.Pedidos p JOIN dbo.Parceiros a ON a.Id=p.ParceiroId JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId
                OUTER APPLY(SELECT SUM(Quantidade) AS Devolvido FROM dbo.Devolucoes WHERE PedidoId=p.Id) d
                WHERE p.Tipo='V' AND p.Situacao='concluido' AND NOT EXISTS(SELECT 1 FROM dbo.Remessas r WHERE r.PedidoId=p.Id)
                AND p.Quantidade>COALESCE(d.Devolvido,0) ORDER BY p.Id DESC");
            remessas.DataSource=Consultar(@"SELECT r.Id,r.PedidoId AS Pedido,a.Nome AS Cliente,t.Nome AS Transportadora,r.Rastreio,r.Quantidade,
                CASE WHEN r.EntregaUtc IS NULL THEN N'Em trânsito' ELSE N'Entregue' END AS Situação,
                r.DespachoUtc AS [Despacho (UTC)],r.EntregaUtc AS [Entrega (UTC)],r.Recebedor
                FROM dbo.Remessas r JOIN dbo.Transportadoras t ON t.Id=r.TransportadoraId JOIN dbo.Pedidos p ON p.Id=r.PedidoId
                JOIN dbo.Parceiros a ON a.Id=p.ParceiroId ORDER BY r.Id DESC");
        }

        private void CadastrarTransportadora()
        {
            string nome = nomeTransportadora.Text.Trim();
            if (nome.Length==0) throw new InvalidOperationException("Informe o nome da transportadora.");
            try
            {
                Gravar("transportadora.criar",c=>{
                    c.CommandText="INSERT dbo.Transportadoras(Nome) OUTPUT inserted.Id VALUES(@nome)";
                    c.Parameters.Add("@nome",SqlDbType.NVarChar,120).Value=nome;
                    return (int)c.ExecuteScalar();
                });
            }
            catch (SqlException ex) when(ex.Number==2601 || ex.Number==2627)
            { throw new InvalidOperationException("Essa transportadora já está cadastrada."); }
            nomeTransportadora.Clear();
        }

        private void DespacharVenda()
        {
            if (!(vendaRemessa.SelectedValue is int pedido) || !(transportadoraRemessa.SelectedValue is int transportadora)
                || rastreio.Text.Trim().Length==0) throw new InvalidOperationException("Selecione a venda, a transportadora e informe o rastreio.");
            try
            {
                Gravar("remessa.despachar",c=>{
                    c.CommandText="EXEC dbo.DespacharVenda @pedido,@transportadora,@rastreio";
                    c.Parameters.Add("@pedido",SqlDbType.Int).Value=pedido;
                    c.Parameters.Add("@transportadora",SqlDbType.Int).Value=transportadora;
                    c.Parameters.Add("@rastreio",SqlDbType.NVarChar,80).Value=rastreio.Text.Trim();
                    return (int)c.ExecuteScalar();
                });
            }
            catch(SqlException ex) when(ex.Number==2601 || ex.Number==2627)
            { throw new InvalidOperationException("Essa referência já está em uso pela transportadora."); }
            rastreio.Clear();
        }

        private void ConfirmarEntrega()
        {
            int id=Selecionado(remessas);
            string quem=recebedor.Text.Trim();
            if (quem.Length==0) throw new InvalidOperationException("Informe quem recebeu a entrega.");
            if(MessageBox.Show(this,$"Confirmar o recebimento da remessa {id} por {quem}?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("remessa.entregar",c=>{
                c.CommandText="EXEC dbo.ConfirmarEntrega @id,@recebedor";
                c.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Parameters.Add("@recebedor",SqlDbType.NVarChar,120).Value=quem;
                c.ExecuteNonQuery();
                return id;
            });
            recebedor.Clear();
        }
    }
}
