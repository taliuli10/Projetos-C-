using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao : Form
    {
        private readonly Sessao sessao;
        private readonly Label estado = new Label { Dock = DockStyle.Bottom, Height = 28 };
        private readonly TabControl abas = new TabControl { Dock = DockStyle.Fill };
        private readonly DataGridView pedidos = NovaGrade();
        private readonly DataGridView parceiros = NovaGrade();
        private readonly DataGridView estoque = NovaGrade();
        private readonly DataGridView movimentos = NovaGrade();
        private readonly DataGridView financeiro = NovaGrade();
        private readonly DataGridView resumo = NovaGrade();
        private readonly ComboBox tipoRelatorio = NovaLista();
        private readonly DataGridView contas = NovaGrade();
        private readonly ComboBox tipo = NovaLista();
        private readonly ComboBox parceiro = NovaLista();
        private readonly ComboBox produto = NovaLista();
        private readonly ComboBox deposito = NovaLista();
        private readonly DateTimePicker vencimento = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110 };
        private readonly NumericUpDown quantidade = new NumericUpDown { DecimalPlaces = 3, Maximum = 999999999.999M, Width = 110 };
        private readonly NumericUpDown preco = new NumericUpDown { DecimalPlaces = 2, Maximum = 9999999999.99M, Width = 110 };
        private readonly TextBox nome = new TextBox { Width = 240, MaxLength = 120 };
        private readonly CheckBox cliente = new CheckBox { Text = "Cliente", AutoSize = true };
        private readonly CheckBox fornecedor = new CheckBox { Text = "Fornecedor", AutoSize = true };
        private readonly ComboBox perfil = NovaLista();
        private readonly DateTimePicker inicio = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110 };
        private readonly DateTimePicker fim = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 110 };

        public Operacao(Sessao sessao)
        {
            this.sessao = sessao;
            Text = "Operações do ERP";
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.FromArgb(246, 246, 242);
            ClientSize = new Size(1050, 600);
            MinimumSize = new Size(780, 490);
            StartPosition = FormStartPosition.CenterParent;
            Padding = new Padding(16);
            BuildTabs();
            Controls.Add(abas);
            Controls.Add(estado);
            Shown += (sender, args) => Executar(Recarregar);
        }

        internal void SelecionarAba(string nome)
        {
            foreach (TabPage aba in abas.TabPages)
                if (aba.Text == nome) { abas.SelectedTab = aba; return; }
            throw new InvalidOperationException("O módulo solicitado não está disponível neste perfil.");
        }

        private void BuildTabs()
        {
            tipo.Items.AddRange(new[] { "Compra", "Venda" });
            tipo.SelectedIndex = 0;
            tipo.SelectedIndexChanged += (sender, args) => Executar(CarregarParceirosDoPedido);
            perfil.Items.AddRange(new[] { "pendente", "usuario", "operador" });
            perfil.SelectedIndex = 0;

            var dados = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AdicionarCampo(dados, "Tipo", tipo);
            AdicionarCampo(dados, "Parceiro", parceiro);
            AdicionarCampo(dados, "Produto", produto);
            AdicionarCampo(dados, "Depósito", deposito);
            AdicionarCampo(dados, "Quantidade", quantidade);
            AdicionarCampo(dados, "Preço unitário", preco);
            AdicionarCampo(dados, "Vencimento", vencimento);
            dados.Enabled = sessao.PodeOperar;
            AdicionarAba("Pedidos", pedidos, dados,
                Botao("Criar pedido", CriarPedido),
                Botao("Reservar venda", () => Processar(pedidos, "reservar")),
                Botao("Receber compra / expedir venda", () => Processar(pedidos, "concluir")),
                Botao("Cancelar pedido", () => Processar(pedidos, "cancelar")),
                Botao("Gerar documento fictício", EmitirDocumentoDemo));

            var parceiroCampos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            AdicionarCampo(parceiroCampos, "Nome", nome);
            parceiroCampos.Controls.AddRange(new Control[] { cliente, fornecedor });
            parceiroCampos.Enabled = sessao.PodeOperar;
            AdicionarAba("Clientes e fornecedores", parceiros, parceiroCampos, Botao("Cadastrar parceiro", CriarParceiro));
            AdicionarAbasEstoque();
            AdicionarAbaInventario();
            AdicionarAbaCatalogo();
            AdicionarFiscalDemo();
            AdicionarTesouraria();
            AdicionarOrdens();
            AdicionarDevolucoes();
            AdicionarCotacoes();
            AdicionarOrganizacao();
            AdicionarTransporte();
            AdicionarCentros();

            inicio.Value = DateTime.Today.AddDays(1 - DateTime.Today.Day);
            var periodo = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            tipoRelatorio.Width = 205;
            tipoRelatorio.Items.AddRange(new[] { "Compras e vendas", "Estoque atual", "Abaixo do mínimo", "Compras a receber", "Fluxo por vencimento", "Vendas por cliente", "Movimento por centro", "Margem por produto" });
            tipoRelatorio.SelectedIndex = 0;
            AdicionarCampo(periodo, "Relatório", tipoRelatorio);
            tipoRelatorio.SelectedIndexChanged += (s,e) =>
            {
                inicio.Enabled = fim.Enabled = tipoRelatorio.SelectedIndex == 0 || tipoRelatorio.SelectedIndex >= 4;
                Executar(CarregarRelatorio);
            };
            AdicionarCampo(periodo, "De (UTC)", inicio);
            AdicionarCampo(periodo, "Até (UTC)", fim);
            AdicionarAba("Relatórios", resumo, periodo, Botao("Filtrar", CarregarRelatorio, false),
                Botao("Exportar CSV", ExportarRelatorio, false));

            if (sessao.Perfil == "administrador")
            {
                var perfis = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
                AdicionarCampo(perfis, "Perfil da conta selecionada", perfil);
                AdicionarAba("Usuários", contas, perfis, Botao("Aplicar perfil", AlterarPerfil));
            }
        }

        private FlowLayoutPanel AdicionarAba(string titulo, DataGridView grade, Control campos, params Button[] botoes)
        {
            var pagina = new TabPage(titulo) { BackColor = BackColor, Padding = new Padding(9) };
            var acoes = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
            acoes.Controls.AddRange(botoes);
            pagina.Controls.Add(grade);
            pagina.Controls.Add(acoes);
            if (campos != null)
                pagina.Controls.Add(campos);
            abas.TabPages.Add(pagina);
            return acoes;
        }

        private Button Botao(string texto, Action acao, bool requerGravacao = true)
        {
            var botao = new Button
            {
                Text = texto, AutoSize = true, Height = 36, Enabled = !requerGravacao || sessao.PodeOperar,
                BackColor = Color.FromArgb(40, 76, 180), ForeColor = Color.White, FlatStyle = FlatStyle.Flat
            };
            botao.Click += (sender, args) => Executar(acao);
            return botao;
        }

        private static void AdicionarCampo(FlowLayoutPanel container, string titulo, Control entrada)
        {
            entrada.AccessibleName = titulo;
            var grupo = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true
            };
            grupo.Controls.Add(new Label { Text = titulo, AutoSize = true });
            grupo.Controls.Add(entrada);
            container.Controls.Add(grupo);
        }

        private static ComboBox NovaLista()
        {
            return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 145 };
        }

        private static DataGridView NovaGrade()
        {
            return new DataGridView
            {
                Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, RowHeadersVisible = false,
                BackgroundColor = Color.FromArgb(246, 246, 242)
            };
        }

        private DataTable Consultar(string sql, bool administrativo = false, Action<SqlCommand> configurar = null)
        {
            using (var connection = new SqlConnection(Acesso.Conexao))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                using (var command = new SqlCommand(sql, connection, transaction))
                using (var adapter = new SqlDataAdapter(command))
                {
                    Acesso.ExigirConsulta(sessao, connection, transaction, administrativo);
                    configurar?.Invoke(command);
                    var tabela = new DataTable();
                    adapter.Fill(tabela);
                    transaction.Commit();
                    return tabela;
                }
            }
        }

        private void CarregarLista(ComboBox lista, string sql)
        {
            object selecionado = lista.SelectedValue;
            lista.DisplayMember = "Nome";
            lista.ValueMember = "Id";
            lista.DataSource = Consultar(sql);
            if (selecionado is int id && ((DataTable)lista.DataSource).Select("Id = " + id).Length > 0)
                lista.SelectedValue = id;
        }

        private void CarregarParceirosDoPedido()
        {
            CarregarLista(parceiro, tipo.SelectedIndex == 0
                ? "SELECT Id, Nome FROM dbo.Parceiros WHERE Fornecedor=1 ORDER BY Nome"
                : "SELECT Id, Nome FROM dbo.Parceiros WHERE Cliente=1 ORDER BY Nome");
        }

        private void Recarregar()
        {
            CarregarParceirosDoPedido();
            CarregarLista(produto, "SELECT Id, Codigo + ' - ' + Nome + ' (' + Unidade + ')' AS Nome FROM dbo.Produtos ORDER BY Nome");
            CarregarLista(deposito, "SELECT Id, Nome FROM dbo.LocaisOperacionais ORDER BY Nome");
            parceiros.DataSource = Consultar("SELECT Id, Nome, Cliente, Fornecedor FROM dbo.Parceiros ORDER BY Nome");
            pedidos.DataSource = Consultar(@"SELECT p.Id, i.OrdemId AS Ordem, CASE p.Tipo WHEN 'C' THEN 'Compra' ELSE 'Venda' END AS Tipo,
p.Situacao AS [Situação], a.Nome AS Parceiro, pr.Codigo AS Produto, d.Nome AS [Depósito], p.Quantidade,
p.Preco AS [Preço], p.Vencimento FROM dbo.Pedidos p
JOIN dbo.Parceiros a ON a.Id=p.ParceiroId JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId
JOIN dbo.Depositos d ON d.Id=p.DepositoId LEFT JOIN dbo.EntregasOrdem en ON en.PedidoId=p.Id
LEFT JOIN dbo.OrdemItens i ON i.Id=en.ItemId ORDER BY p.Id DESC");
            RecarregarEstoque();
            RecarregarInventario();
            CarregarDocumentosDemo();
            catalogo.DataSource = Consultar(@"SELECT N'Categoria' AS Tipo, Nome, CAST(NULL AS nvarchar(10)) AS Sigla FROM dbo.Categorias
                UNION ALL SELECT N'Unidade', Nome, Sigla FROM dbo.Unidades ORDER BY Tipo, Nome");
            RecarregarTesouraria();
            CarregarOrdens();
            CarregarDevolucoes();
            CarregarCotacoes();
            CarregarOrganizacao();
            CarregarTransporte();
            if (sessao.Perfil == "administrador")
                contas.DataSource = Consultar("SELECT id AS Id, usuario AS [Usuário], nomeUsuario AS Nome, nivelAcesso AS Perfil FROM dbo.Usuarios ORDER BY usuario", true);
        }

        private DataTable ResumoDoPeriodo()
        {
            if (inicio.Enabled && inicio.Value.Date > fim.Value.Date)
                throw new InvalidOperationException("A data inicial deve vir antes da data final.");

            if (tipoRelatorio.SelectedIndex == 1 || tipoRelatorio.SelectedIndex == 2)
                return Consultar(@"SELECT l.Empresa,l.Filial,l.Deposito AS Depósito,p.Codigo AS Código,p.Nome AS Produto,
                    p.Unidade,e.Saldo,e.Reservado,e.Saldo-e.Reservado AS Disponível,e.Minimo AS Mínimo
                    FROM dbo.Estoque e JOIN dbo.LocaisOperacionais l ON l.Id=e.DepositoId JOIN dbo.Produtos p ON p.Id=e.ProdutoId
                    WHERE @minimo=0 OR e.Saldo-e.Reservado<e.Minimo ORDER BY l.Empresa,l.Filial,l.Deposito,p.Nome",
                    configurar:c=>c.Parameters.Add("@minimo",SqlDbType.Bit).Value=tipoRelatorio.SelectedIndex==2);
            if (tipoRelatorio.SelectedIndex == 3)
                return Consultar(@"SELECT N'Ordem' AS Origem,o.Id,a.Nome AS Fornecedor,p.Nome AS Produto,i.Unidade,i.Quantidade-i.Atendido AS Pendente,l.Nome AS Local
                    FROM dbo.Ordens o JOIN dbo.OrdemItens i ON i.OrdemId=o.Id JOIN dbo.Parceiros a ON a.Id=o.ParceiroId
                    JOIN dbo.Produtos p ON p.Id=i.ProdutoId JOIN dbo.LocaisOperacionais l ON l.Id=o.DepositoId
                    WHERE o.Tipo='C' AND o.Situacao='aberta' AND i.Quantidade>i.Atendido
                    UNION ALL SELECT N'Pedido',pe.Id,a.Nome,p.Nome,p.Unidade,pe.Quantidade,l.Nome FROM dbo.Pedidos pe
                    JOIN dbo.Parceiros a ON a.Id=pe.ParceiroId JOIN dbo.Produtos p ON p.Id=pe.ProdutoId JOIN dbo.LocaisOperacionais l ON l.Id=pe.DepositoId
                    WHERE pe.Tipo='C' AND pe.Situacao='aberto' ORDER BY Fornecedor,Produto");
            if (tipoRelatorio.SelectedIndex == 7)
                return Consultar("SELECT * FROM dbo.MargemPorProduto(@inicio,@fim) ORDER BY Produto,Código",
                    configurar:c=>{
                        c.Parameters.Add("@inicio",SqlDbType.Date).Value=inicio.Value.Date;
                        c.Parameters.Add("@fim",SqlDbType.Date).Value=fim.Value.Date;
                    });
            if (tipoRelatorio.SelectedIndex == 6)
                return Consultar(@"SELECT COALESCE(Centro,N'Sem classificação') AS Centro,
                    SUM(CASE WHEN Natureza='V' THEN Valor ELSE 0 END) AS Receitas,
                    SUM(CASE WHEN Natureza='C' THEN Valor ELSE 0 END) AS Despesas
                    FROM dbo.FinanceiroPorCentro WHERE Vencimento BETWEEN @inicio AND @fim
                    GROUP BY CentroId,Centro ORDER BY Centro",configurar:c=>{
                        c.Parameters.Add("@inicio",SqlDbType.Date).Value=inicio.Value.Date;
                        c.Parameters.Add("@fim",SqlDbType.Date).Value=fim.Value.Date;
                    });
            if (tipoRelatorio.SelectedIndex >= 4)
            {
                string sql = tipoRelatorio.SelectedIndex == 4
                    ? @"SELECT Vencimento,SUM(CASE WHEN Natureza='V' THEN Valor ELSE 0 END) AS Entradas,
                        SUM(CASE WHEN Natureza='C' THEN Valor ELSE 0 END) AS Saídas FROM dbo.FinanceiroUnificado
                        WHERE BaixadoEm IS NULL AND Vencimento BETWEEN @inicio AND @fim GROUP BY Vencimento ORDER BY Vencimento"
                    : @"SELECT a.Nome AS Cliente,COUNT(*) AS Expedições,SUM(t.Valor) AS [Valor bruto] FROM dbo.Pedidos p
                        JOIN dbo.Parceiros a ON a.Id=p.ParceiroId JOIN dbo.Titulos t ON t.PedidoId=p.Id JOIN dbo.Movimentos m ON m.PedidoId=p.Id
                        WHERE p.Tipo='V' AND m.DataUtc>=@inicio AND m.DataUtc<DATEADD(day,1,@fim) GROUP BY a.Id,a.Nome ORDER BY a.Nome";
                return Consultar(sql,configurar:c=>{
                    c.Parameters.Add("@inicio",SqlDbType.Date).Value=inicio.Value.Date;
                    c.Parameters.Add("@fim",SqlDbType.Date).Value=fim.Value.Date;
                });
            }

            return Consultar(@"SELECT CASE p.Tipo WHEN 'C' THEN 'Compras' ELSE 'Vendas' END AS Tipo,
COUNT(*) AS Pedidos, SUM(t.Valor) AS Total,
SUM(CASE WHEN t.BaixadoEm IS NULL THEN t.Valor-COALESCE(x.Pago,0) ELSE 0 END) AS [Em aberto],
SUM(CASE WHEN t.BaixadoEm IS NOT NULL THEN t.Valor ELSE COALESCE(x.Pago,0) END) AS Baixado
FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId JOIN dbo.Movimentos m ON m.PedidoId=p.Id
OUTER APPLY (SELECT SUM(Valor) AS Pago FROM dbo.Parcelas WHERE PedidoId=p.Id AND BaixadoEm IS NOT NULL) x
WHERE m.DataUtc>=@inicio AND m.DataUtc<@fim
GROUP BY p.Tipo ORDER BY p.Tipo", configurar: command =>
            {
                command.Parameters.Add("@inicio", SqlDbType.Date).Value = inicio.Value.Date;
                command.Parameters.Add("@fim", SqlDbType.Date).Value = fim.Value.Date.AddDays(1);
            });
        }

        private void CarregarRelatorio()
        {
            DataTable dados = ResumoDoPeriodo();
            resumo.DataSource = dados;
            estado.Text = dados.Rows.Count == 0 ? "Nenhum registro para este filtro." : "Relatório atualizado.";
        }

        private void ExportarRelatorio()
        {
            DataTable dados = ResumoDoPeriodo();
            resumo.DataSource = dados;
            using (var dialogo = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "resumo-erp.csv" })
            {
                if (dialogo.ShowDialog(this) != DialogResult.OK)
                    return;
                var cultura = CultureInfo.GetCultureInfo("pt-BR");
                try
                {
                    using (var arquivo = new StreamWriter(dialogo.FileName, false, new System.Text.UTF8Encoding(true)))
                    {
                        arquivo.WriteLine(string.Join(";",dados.Columns.Cast<DataColumn>().Select(x=>CampoCsv(x.ColumnName,cultura))));
                        foreach (DataRow linha in dados.Rows)
                        {
                            arquivo.WriteLine(string.Join(";",linha.ItemArray.Select(x=>CampoCsv(x,cultura))));
                        }
                    }
                    estado.Text = "Resumo exportado.";
                }
                catch (IOException)
                {
                    estado.Text = "Não foi possível gravar o arquivo CSV.";
                }
                catch (UnauthorizedAccessException)
                {
                    estado.Text = "Você não tem acesso à pasta selecionada.";
                }
            }
        }

        private static string CampoCsv(object valor,CultureInfo cultura)
        {
            string texto = valor is DateTime data ? data.ToString("dd/MM/yyyy",cultura) : Convert.ToString(valor,cultura);
            string inicioCampo = texto.TrimStart();
            if (valor is string && (texto.StartsWith("\t") || texto.StartsWith("\r") || texto.StartsWith("\n") ||
                (inicioCampo.Length>0 && "=+-@".IndexOf(inicioCampo[0])>=0))) texto="'"+texto;
            return "\"" + texto.Replace("\"","\"\"") + "\"";
        }

        private void CriarParceiro()
        {
            if (nome.Text.Trim().Length == 0 || (!cliente.Checked && !fornecedor.Checked))
                throw new InvalidOperationException("Informe o nome e selecione Cliente ou Fornecedor.");
            Gravar("parceiro.criar", command =>
            {
                command.CommandText = "INSERT dbo.Parceiros(Nome,Cliente,Fornecedor) OUTPUT inserted.Id VALUES(@nome,@cliente,@fornecedor)";
                command.Parameters.Add("@nome", SqlDbType.NVarChar, 120).Value = nome.Text.Trim();
                command.Parameters.Add("@cliente", SqlDbType.Bit).Value = cliente.Checked;
                command.Parameters.Add("@fornecedor", SqlDbType.Bit).Value = fornecedor.Checked;
                return (int)command.ExecuteScalar();
            });
            nome.Clear();
        }

        private void CriarPedido()
        {
            if (!(parceiro.SelectedValue is int parceiroId) || !(produto.SelectedValue is int produtoId)
                || !(deposito.SelectedValue is int depositoId)
                || Math.Round(quantidade.Value * preco.Value, 2, MidpointRounding.AwayFromZero) <= 0)
                throw new InvalidOperationException("Selecione parceiro, produto e depósito. Informe quantidade e preço com total de pelo menos 0,01.");

            Gravar("pedido.criar", command =>
            {
                command.CommandText = @"INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento)
OUTPUT inserted.Id
SELECT @tipo,'aberto',Id,@produto,@deposito,@quantidade,@preco,@vencimento
FROM dbo.Parceiros WHERE Id=@parceiro AND ((@tipo='C' AND Fornecedor=1) OR (@tipo='V' AND Cliente=1))";
                command.Parameters.Add("@tipo", SqlDbType.Char, 1).Value = tipo.SelectedIndex == 0 ? "C" : "V";
                command.Parameters.Add("@parceiro", SqlDbType.Int).Value = parceiroId;
                command.Parameters.Add("@produto", SqlDbType.Int).Value = produtoId;
                command.Parameters.Add("@deposito", SqlDbType.Int).Value = depositoId;
                var quantidadeSql = command.Parameters.Add("@quantidade", SqlDbType.Decimal);
                quantidadeSql.Precision = 12;
                quantidadeSql.Scale = 3;
                quantidadeSql.Value = quantidade.Value;
                var precoSql = command.Parameters.Add("@preco", SqlDbType.Decimal);
                precoSql.Precision = 12;
                precoSql.Scale = 2;
                precoSql.Value = preco.Value;
                command.Parameters.Add("@vencimento", SqlDbType.Date).Value = vencimento.Value.Date;
                if (!(command.ExecuteScalar() is int id))
                    throw new InvalidOperationException("O parceiro selecionado não atende ao tipo do pedido.");
                return id;
            });
            quantidade.Value = 0;
            preco.Value = 0;
        }

        private void Processar(DataGridView grade, string acao)
        {
            int id = Selecionado(grade);
            if (acao != "reservar")
            {
                string acaoVisivel = acao == "cancelar" ? "cancelar o pedido"
                    : acao == "baixar" ? "baixar o título do pedido"
                    : ((DataRowView)grade.CurrentRow.DataBoundItem)["Tipo"].ToString() == "Compra"
                        ? "receber a compra" : "expedir a venda";
                if (MessageBox.Show(this, $"Confirma {acaoVisivel} nº {id}?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
            }
            Gravar("pedido." + acao, command =>
            {
                command.CommandText = "dbo.ProcessarPedido";
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                command.Parameters.Add("@acao", SqlDbType.VarChar, 12).Value = acao;
                command.ExecuteNonQuery();
                return id;
            });
        }

        private void AlterarPerfil()
        {
            int id = Selecionado(contas);
            Gravar("usuario.perfil", command =>
            {
                command.CommandText = @"UPDATE alvo SET nivelAcesso=@perfil
FROM dbo.Usuarios alvo
WHERE alvo.id=@id AND alvo.id<>@autor AND ISNULL(alvo.nivelAcesso,'')<>'administrador'
  AND EXISTS(SELECT 1 FROM dbo.Usuarios WHERE id=@autor AND nivelAcesso='administrador');";
                command.Parameters.Add("@id", SqlDbType.Int).Value = id;
                command.Parameters.Add("@autor", SqlDbType.Int).Value = sessao.Id;
                command.Parameters.Add("@perfil", SqlDbType.VarChar, 20).Value = (string)perfil.SelectedItem;
                if (command.ExecuteNonQuery() != 1)
                    throw new SecurityException("Sua conta não pode alterar o perfil selecionado.");
                return id;
            });
        }

        private static int Selecionado(DataGridView grade)
        {
            if (!(grade.CurrentRow?.DataBoundItem is DataRowView item))
                throw new InvalidOperationException("Selecione uma linha na lista.");
            return (int)item[0];
        }

        private void Gravar(string acao, Func<SqlCommand, int?> operacao)
        {
            using (var connection = new SqlConnection(Acesso.Conexao))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    Acesso.ExigirOperacao(sessao, connection, transaction);
                    int? id = operacao(command);
                    if (id.HasValue)
                        Acesso.Auditar(sessao, connection, transaction, acao, id.Value);
                    transaction.Commit();
                }
            }
            try
            {
                Recarregar();
                estado.Text = "Operação concluída.";
            }
            catch (SqlException)
            {
                estado.Text = "Gravação confirmada. Reabra o módulo para atualizar a lista.";
            }
            catch (SecurityException)
            {
                estado.Text = "Gravação confirmada. Seu acesso à consulta foi alterado.";
            }
        }

        private void Executar(Action acao)
        {
            try { acao(); }
            catch (InvalidOperationException ex) { estado.Text = ex.Message; }
            catch (SecurityException ex) { estado.Text = ex.Message; }
            catch (SqlException ex)
            {
                estado.Text = (ex.Number >= 50001 && ex.Number <= 50005)
                    || (ex.Number >= 50101 && ex.Number <= 50105)
                    || (ex.Number >= 50201 && ex.Number <= 50205)
                    || (ex.Number >= 50401 && ex.Number <= 50404)
                    || (ex.Number >= 50501 && ex.Number <= 50503)
                    || (ex.Number >= 50601 && ex.Number <= 50605)
                    || (ex.Number >= 51001 && ex.Number <= 51005)
                    || (ex.Number >= 50901 && ex.Number <= 50903)
                    || (ex.Number >= 50801 && ex.Number <= 50804)
                    || (ex.Number >= 50701 && ex.Number <= 50705)
                    ? ex.Message : "Não foi possível acessar o banco. Confira a instalação e tente novamente.";
            }
        }
    }
}
