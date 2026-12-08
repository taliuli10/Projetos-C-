using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataGridView centros = NovaGrade();
        private readonly TextBox nomeCentro = new TextBox { Width=200,MaxLength=80 };
        private readonly ComboBox centroTitulo = NovaLista();

        private void AdicionarCentros()
        {
            var campos = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, Enabled=sessao.PodeOperar };
            AdicionarCampo(campos,"Nome do centro de custo",nomeCentro);
            AdicionarAba("Centros de custo",centros,campos,Botao("Cadastrar centro",CadastrarCentro));
        }

        private void CadastrarCentro()
        {
            string nome = nomeCentro.Text.Trim();
            if (nome.Length==0) throw new InvalidOperationException("Informe o nome do centro de custo.");
            try
            {
                Gravar("centro.criar",c=>{
                    c.CommandText="INSERT dbo.CentrosCusto(Nome) OUTPUT inserted.Id VALUES(@nome)";
                    c.Parameters.Add("@nome",SqlDbType.NVarChar,80).Value=nome;
                    return (int)c.ExecuteScalar();
                });
            }
            catch (SqlException ex) when (ex.Number==2601 || ex.Number==2627)
            {
                throw new InvalidOperationException("Esse centro de custo já existe.");
            }
            nomeCentro.Clear();
        }

        private void ClassificarPedido()
        {
            Selecionado(financeiro);
            int pedido=(int)((DataRowView)financeiro.CurrentRow.DataBoundItem)["Pedido"];
            if (!(centroTitulo.SelectedValue is int centro)) throw new InvalidOperationException("Selecione o centro de custo.");
            if (MessageBox.Show(this,$"Classificar o pedido {pedido}, suas parcelas e devoluções em {centroTitulo.Text}?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("centro.classificar",c=>{
                c.CommandText="INSERT dbo.ClassificacoesCusto(PedidoId,CentroId) OUTPUT inserted.Id VALUES(@pedido,@centro)";
                c.Parameters.Add("@pedido",SqlDbType.Int).Value=pedido;
                c.Parameters.Add("@centro",SqlDbType.Int).Value=centro;
                return (int)c.ExecuteScalar();
            });
        }
    }
}
