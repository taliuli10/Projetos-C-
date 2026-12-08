using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly ComboBox contaBaixa = NovaLista(), contaExtrato = NovaLista(), sentidoExtrato = NovaLista();
        private readonly ComboBox lancamentoExtrato = NovaLista(), filtroTitulos = NovaLista();
        private readonly DataGridView extrato = NovaGrade(), caixa = NovaGrade(), previsao = NovaGrade();
        private readonly DateTimePicker diaExtrato = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 105 };
        private readonly TextBox referenciaExtrato = new TextBox { Width = 145, MaxLength = 80 };
        private readonly NumericUpDown valorExtrato = new NumericUpDown { DecimalPlaces = 2, Maximum = 99999999999999999999.99M, Width = 140 };

        private void AdicionarTesouraria()
        {
            var campos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AdicionarCampo(campos, "Conta para baixa", contaBaixa);
            contaBaixa.Enabled = sessao.PodeOperar;
            filtroTitulos.Items.AddRange(new[] { "Todos", "Em aberto", "Vencidos", "Baixados" });
            filtroTitulos.SelectedIndex = 0;
            AdicionarCampo(campos, "Exibir títulos", filtroTitulos);
            filtroTitulos.SelectedIndexChanged += (s,e) => Executar(CarregarTitulos);
            AdicionarAba("Financeiro", financeiro, campos, Botao("Baixar título", LiquidarTitulo));
            AdicionarAba("Caixa e bancos", caixa, null);
            AdicionarAba("Fluxo previsto", previsao, null);

            var entrada = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Enabled = sessao.PodeOperar };
            sentidoExtrato.Items.AddRange(new[] { "Crédito", "Débito" });
            sentidoExtrato.SelectedIndex = 0;
            AdicionarCampo(entrada, "Conta do extrato", contaExtrato);
            AdicionarCampo(entrada, "Referência fictícia", referenciaExtrato);
            AdicionarCampo(entrada, "Data do extrato", diaExtrato);
            AdicionarCampo(entrada, "Sentido", sentidoExtrato);
            AdicionarCampo(entrada, "Valor", valorExtrato);
            lancamentoExtrato.Width = 310;
            AdicionarCampo(entrada, "Lançamento interno para conciliar", lancamentoExtrato);
            AdicionarAba("Extrato (simulação)", extrato, entrada, Botao("Registrar linha fictícia", RegistrarExtrato),
                Botao("Conciliar linha selecionada", ConciliarExtrato));
        }

        private void CarregarTitulos()
        {
            financeiro.DataSource = Consultar(@"SELECT p.Id AS Pedido, CASE p.Tipo WHEN 'C' THEN N'A pagar' ELSE N'A receber' END AS Tipo,
                a.Nome AS Parceiro,t.Valor,p.Vencimento, t.BaixadoEm AS [Baixado em (UTC)],c.Nome AS Conta
                FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
                LEFT JOIN dbo.LancamentosTesouraria l ON l.PedidoId=p.Id LEFT JOIN dbo.ContasTesouraria c ON c.Id=l.ContaId
                WHERE @f=0 OR (@f=1 AND t.BaixadoEm IS NULL) OR (@f=2 AND t.BaixadoEm IS NULL AND p.Vencimento<CONVERT(date,GETDATE()))
                  OR (@f=3 AND t.BaixadoEm IS NOT NULL) ORDER BY p.Vencimento,p.Id",
                configurar: c => c.Parameters.Add("@f",SqlDbType.Int).Value = filtroTitulos.SelectedIndex);
        }

        private void RecarregarTesouraria()
        {
            CarregarTitulos();
            const string contasSql = "SELECT Id,Nome FROM dbo.ContasTesouraria ORDER BY Nome";
            CarregarLista(contaBaixa,contasSql);
            CarregarLista(contaExtrato,contasSql);
            CarregarLista(lancamentoExtrato,@"SELECT l.Id,CONCAT(c.Nome,' | Pedido ',l.PedidoId,' | ',CONVERT(char(10),l.Dia,103),' | ',l.Valor) AS Nome
                FROM dbo.LancamentosTesouraria l JOIN dbo.ContasTesouraria c ON c.Id=l.ContaId
                WHERE NOT EXISTS(SELECT 1 FROM dbo.ExtratoDemonstracao e WHERE e.LancamentoId=l.Id) ORDER BY l.Id DESC");
            caixa.DataSource = Consultar(@"SELECT c.Nome AS Conta, COALESCE(SUM(l.Valor),0) AS Saldo,
                COALESCE(SUM(CASE WHEN e.Id IS NOT NULL THEN l.Valor ELSE 0 END),0) AS Conciliado
                FROM dbo.ContasTesouraria c LEFT JOIN dbo.LancamentosTesouraria l ON l.ContaId=c.Id
                LEFT JOIN dbo.ExtratoDemonstracao e ON e.LancamentoId=l.Id GROUP BY c.Id,c.Nome ORDER BY c.Nome");
            extrato.DataSource = Consultar(@"SELECT e.Id,c.Nome AS Conta,e.Referencia AS Referência,e.Dia,e.Valor,l.PedidoId AS Pedido,
                CASE WHEN l.Id IS NULL THEN N'Pendente' ELSE N'Conciliado' END AS Situação
                FROM dbo.ExtratoDemonstracao e JOIN dbo.ContasTesouraria c ON c.Id=e.ContaId
                LEFT JOIN dbo.LancamentosTesouraria l ON l.Id=e.LancamentoId ORDER BY e.Dia DESC,e.Id DESC");
            previsao.DataSource = Consultar(@"SELECT p.Vencimento,SUM(CASE WHEN p.Tipo='V' THEN t.Valor ELSE 0 END) AS Entradas,
                SUM(CASE WHEN p.Tipo='C' THEN t.Valor ELSE 0 END) AS Saídas,SUM(CASE WHEN p.Tipo='V' THEN t.Valor ELSE -t.Valor END) AS Líquido
                FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId WHERE t.BaixadoEm IS NULL GROUP BY p.Vencimento ORDER BY p.Vencimento");
        }

        private void LiquidarTitulo()
        {
            int pedido = Selecionado(financeiro);
            if (!(contaBaixa.SelectedValue is int conta)) throw new InvalidOperationException("Selecione a conta.");
            if (MessageBox.Show(this,$"Baixar o título do pedido {pedido} em {contaBaixa.Text}?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("financeiro.baixar",c =>
            {
                c.CommandText = "EXEC dbo.LiquidarTitulo @pedido,@conta";
                c.Parameters.Add("@pedido",SqlDbType.Int).Value = pedido;
                c.Parameters.Add("@conta",SqlDbType.Int).Value = conta;
                c.ExecuteNonQuery();
                return pedido;
            });
        }

        private void RegistrarExtrato()
        {
            string referencia = referenciaExtrato.Text.Trim();
            if (!(contaExtrato.SelectedValue is int conta) || referencia.Length==0 || valorExtrato.Value==0)
                throw new InvalidOperationException("Informe conta, referência e valor positivo.");
            try
            {
                Gravar("extrato.demo.registrar",c =>
                {
                    c.CommandText = "INSERT dbo.ExtratoDemonstracao(ContaId,Referencia,Dia,Valor) OUTPUT inserted.Id VALUES(@conta,@ref,@dia,@valor)";
                    c.Parameters.Add("@conta",SqlDbType.Int).Value = conta;
                    c.Parameters.Add("@ref",SqlDbType.NVarChar,80).Value = referencia;
                    c.Parameters.Add("@dia",SqlDbType.Date).Value = diaExtrato.Value.Date;
                    var valor = c.Parameters.Add("@valor",SqlDbType.Decimal);
                    valor.Precision=22;
                    valor.Scale=2;
                    valor.Value = sentidoExtrato.SelectedIndex==0 ? valorExtrato.Value : -valorExtrato.Value;
                    return (int)c.ExecuteScalar();
                });
            }
            catch(SqlException ex) when(ex.Number==2601 || ex.Number==2627)
            {
                throw new InvalidOperationException("Esta referência já consta no extrato da conta.");
            }
            referenciaExtrato.Clear();
            valorExtrato.Value=0;
        }

        private void ConciliarExtrato()
        {
            int id = Selecionado(extrato);
            if (!(lancamentoExtrato.SelectedValue is int lancamento)) throw new InvalidOperationException("Selecione um lançamento pendente.");
            Gravar("extrato.demo.conciliar",c =>
            {
                c.CommandText = "EXEC dbo.ConciliarExtratoDemo @id,@lancamento";
                c.Parameters.Add("@id",SqlDbType.Int).Value = id;
                c.Parameters.Add("@lancamento",SqlDbType.Int).Value = lancamento;
                c.ExecuteNonQuery();
                return id;
            });
        }
    }
}
