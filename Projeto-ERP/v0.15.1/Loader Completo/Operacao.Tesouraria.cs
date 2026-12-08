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

        private readonly ComboBox condicaoTitulo=NovaLista();
        private readonly DataGridView condicoes=NovaGrade();
        private readonly TextBox nomeCondicao=new TextBox { Width=180,MaxLength=80 };
        private readonly NumericUpDown numeroParcelas=new NumericUpDown { Minimum=2,Maximum=120,Value=2 };
        private readonly NumericUpDown intervalo=new NumericUpDown { Minimum=1,Maximum=365,Value=30 };

        private void CadastrarCondicao()
        {
            if (nomeCondicao.Text.Trim().Length==0) throw new InvalidOperationException("Informe o nome da condição.");
            Gravar("condicao.criar",c=>{
                c.CommandText="INSERT dbo.CondicoesPagamento(Nome,Numero,IntervaloDias) OUTPUT inserted.Id VALUES(@nome,@n,@dias)";
                c.Parameters.Add("@nome",SqlDbType.NVarChar,80).Value=nomeCondicao.Text.Trim();
                c.Parameters.Add("@n",SqlDbType.Int).Value=(int)numeroParcelas.Value;
                c.Parameters.Add("@dias",SqlDbType.Int).Value=(int)intervalo.Value;
                return (int)c.ExecuteScalar();
            });
        }

        private void Parcelar()
        {
            int pedido=Selecionado(financeiro);
            if ((string)((DataRowView)financeiro.CurrentRow.DataBoundItem)["Origem"]!="Pedido" || !(condicaoTitulo.SelectedValue is int condicao))
                throw new InvalidOperationException("Selecione um título de pedido e uma condição.");
            if (MessageBox.Show(this,$"Parcelar o pedido {pedido} com a condição {condicaoTitulo.Text}?",Text,MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar("titulo.parcelar",c=>{
                c.CommandText="EXEC dbo.ParcelarTitulo @pedido,@condicao";
                c.Parameters.Add("@pedido",SqlDbType.Int).Value=pedido;
                c.Parameters.Add("@condicao",SqlDbType.Int).Value=condicao;
                c.ExecuteNonQuery();
                return pedido;
            });
        }

        private void AdicionarTesouraria()
        {
            var campos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AdicionarCampo(campos, "Conta para baixa", contaBaixa);
            contaBaixa.Enabled = sessao.PodeOperar;
            filtroTitulos.Items.AddRange(new[] { "Todos", "Em aberto", "Vencidos", "Baixados" });
            filtroTitulos.SelectedIndex = 0;
            AdicionarCampo(campos, "Exibir títulos", filtroTitulos);
            filtroTitulos.SelectedIndexChanged += (s,e) => Executar(CarregarTitulos);
            AdicionarCampo(campos,"Condição para parcelamento",condicaoTitulo);
            AdicionarCampo(campos,"Centro do pedido",centroTitulo);
            AdicionarAba("Financeiro", financeiro, campos, Botao("Baixar título", LiquidarTitulo),Botao("Parcelar pedido",Parcelar),Botao("Classificar pedido",ClassificarPedido));
            var plano=new FlowLayoutPanel { Dock=DockStyle.Top,AutoSize=true,Enabled=sessao.PodeOperar };
            AdicionarCampo(plano,"Nome da condição",nomeCondicao);
            AdicionarCampo(plano,"Número de parcelas",numeroParcelas);
            AdicionarCampo(plano,"Intervalo em dias",intervalo);
            AdicionarAba("Condições de pagamento",condicoes,plano,Botao("Cadastrar condição",CadastrarCondicao));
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
            financeiro.DataSource = Consultar(@"SELECT f.Id,f.Origem,CASE f.Natureza WHEN 'C' THEN N'A pagar' ELSE N'A receber' END AS Tipo,
                f.PedidoId AS Pedido,f.Centro,f.Parceiro,f.Valor,f.Vencimento,f.BaixadoEm AS [Baixado em (UTC)],c.Nome AS Conta
                FROM dbo.FinanceiroPorCentro f LEFT JOIN dbo.ContasTesouraria c ON c.Id=f.ContaId
                WHERE @f=0 OR (@f=1 AND f.BaixadoEm IS NULL) OR (@f=2 AND f.BaixadoEm IS NULL AND f.Vencimento<CONVERT(date,GETDATE()))
                  OR (@f=3 AND f.BaixadoEm IS NOT NULL) ORDER BY f.Vencimento,f.Origem,f.Id",
                configurar: c => c.Parameters.Add("@f",SqlDbType.Int).Value = filtroTitulos.SelectedIndex);
        }

        private void RecarregarTesouraria()
        {
            CarregarTitulos();
            CarregarLista(centroTitulo,"SELECT Id,Nome FROM dbo.CentrosCusto ORDER BY Nome");
            centros.DataSource=Consultar("SELECT Id,Nome FROM dbo.CentrosCusto ORDER BY Nome");
            CarregarLista(condicaoTitulo,"SELECT Id,Nome FROM dbo.CondicoesPagamento ORDER BY Nome");
            condicoes.DataSource=Consultar("SELECT Id,Nome,Numero AS Parcelas,IntervaloDias AS [Intervalo em dias] FROM dbo.CondicoesPagamento ORDER BY Nome");
            const string contasSql = "SELECT Id,Nome FROM dbo.ContasTesouraria ORDER BY Nome";
            CarregarLista(contaBaixa,contasSql);
            CarregarLista(contaExtrato,contasSql);
            CarregarLista(lancamentoExtrato,@"SELECT l.Id,CONCAT(c.Nome,CASE WHEN l.ParcelaId IS NOT NULL THEN N' | Parcela ' WHEN l.PedidoId IS NULL THEN N' | Devolução ' ELSE N' | Pedido ' END,
                COALESCE(l.PedidoId,l.DevolucaoId,l.ParcelaId),' | ',CONVERT(char(10),l.Dia,103),' | ',l.Valor) AS Nome
                FROM dbo.LancamentosTesouraria l JOIN dbo.ContasTesouraria c ON c.Id=l.ContaId
                WHERE NOT EXISTS(SELECT 1 FROM dbo.ExtratoDemonstracao e WHERE e.LancamentoId=l.Id) ORDER BY l.Id DESC");
            caixa.DataSource = Consultar(@"SELECT c.Nome AS Conta, COALESCE(SUM(l.Valor),0) AS Saldo,
                COALESCE(SUM(CASE WHEN e.Id IS NOT NULL THEN l.Valor ELSE 0 END),0) AS Conciliado
                FROM dbo.ContasTesouraria c LEFT JOIN dbo.LancamentosTesouraria l ON l.ContaId=c.Id
                LEFT JOIN dbo.ExtratoDemonstracao e ON e.LancamentoId=l.Id GROUP BY c.Id,c.Nome ORDER BY c.Nome");
            extrato.DataSource = Consultar(@"SELECT e.Id,c.Nome AS Conta,e.Referencia AS Referência,e.Dia,e.Valor,l.PedidoId AS Pedido,l.DevolucaoId AS Devolução,l.ParcelaId AS Parcela,
                CASE WHEN l.Id IS NULL THEN N'Pendente' ELSE N'Conciliado' END AS Situação
                FROM dbo.ExtratoDemonstracao e JOIN dbo.ContasTesouraria c ON c.Id=e.ContaId
                LEFT JOIN dbo.LancamentosTesouraria l ON l.Id=e.LancamentoId ORDER BY e.Dia DESC,e.Id DESC");
            previsao.DataSource = Consultar(@"SELECT Vencimento,SUM(CASE WHEN Natureza='V' THEN Valor ELSE 0 END) AS Entradas,
                SUM(CASE WHEN Natureza='C' THEN Valor ELSE 0 END) AS Saídas,SUM(CASE WHEN Natureza='V' THEN Valor ELSE -Valor END) AS Líquido
                FROM dbo.FinanceiroUnificado WHERE BaixadoEm IS NULL GROUP BY Vencimento ORDER BY Vencimento");
        }

        private void LiquidarTitulo()
        {
            int pedido = Selecionado(financeiro);
            if (!(contaBaixa.SelectedValue is int conta)) throw new InvalidOperationException("Selecione a conta.");
            string origem = (string)((DataRowView)financeiro.CurrentRow.DataBoundItem)["Origem"];
            if (MessageBox.Show(this,$"Baixar o título de {origem.ToLower()} nº {pedido} em {contaBaixa.Text}?",Text,
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            Gravar(origem=="Pedido" ? "financeiro.baixar" : origem=="Parcela" ? "parcela.baixar" : "devolucao.baixar",c =>
            {
                c.CommandText = origem=="Pedido" ? "EXEC dbo.LiquidarTitulo @pedido,@conta" : origem=="Parcela" ? "EXEC dbo.LiquidarParcela @pedido,@conta" : "EXEC dbo.LiquidarDevolucao @pedido,@conta";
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
