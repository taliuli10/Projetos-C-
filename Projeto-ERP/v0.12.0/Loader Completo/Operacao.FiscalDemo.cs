using System;
using System.Data;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataGridView documentosDemo = NovaGrade();
        private readonly TextBox motivoFiscal = new TextBox { Width = 300, MaxLength = 200 };

        private void AdicionarFiscalDemo()
        {
            var campos = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top };
            campos.Controls.Add(new Label { Text = "Ambiente fictício · Vitória–ES · Documentos sem valor fiscal", AutoSize = true });
            motivoFiscal.Enabled = sessao.PodeOperar;
            AdicionarCampo(campos, "Motivo do cancelamento", motivoFiscal);
            AdicionarAba("Fiscal (simulação)", documentosDemo, campos, Botao("Cancelar documento", CancelarDocumentoDemo));
        }

        private void EmitirDocumentoDemo()
        {
            int pedido = Selecionado(pedidos);
            Gravar("fiscal.demo.emitir", command =>
            {
                command.CommandText = "EXEC dbo.EmitirDocumentoDemo @pedido";
                command.Parameters.Add("@pedido", SqlDbType.Int).Value = pedido;
                return (int)command.ExecuteScalar();
            });
        }

        private void CancelarDocumentoDemo()
        {
            int id = Selecionado(documentosDemo);
            string motivo = motivoFiscal.Text.Trim();
            if (motivo.Length == 0) throw new InvalidOperationException("Informe o motivo do cancelamento.");
            if (MessageBox.Show(this, $"Cancelar o documento de demonstração nº {id}?", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Gravar("fiscal.demo.cancelar", command =>
            {
                command.CommandText = "EXEC dbo.CancelarDocumentoDemo @id,@motivo";
                command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                command.Parameters.Add("@motivo", SqlDbType.NVarChar, 200).Value = motivo;
                command.ExecuteNonQuery();
                return id;
            });
            motivoFiscal.Clear();
        }

        private void CarregarDocumentosDemo()
        {
            documentosDemo.DataSource = Consultar(@"SELECT Id, PedidoId AS Pedido,
                CASE WHEN CanceladoEm IS NULL THEN N'Emitido' ELSE N'Cancelado' END AS Situação,
                Emitente, Municipio AS Município, UF, Destinatario AS Destinatário, Produto, Unidade, Quantidade, Valor,
                EmitidoEm AS [Emissão (UTC)], CanceladoEm AS [Cancelamento (UTC)], Motivo
                FROM dbo.DocumentosDemonstracao ORDER BY Id DESC");
            documentosDemo.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        }
    }
}
