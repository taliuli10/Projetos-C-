using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Security;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace Loader_Completo
{
    internal sealed class Produtos : Form
    {
        private readonly Sessao sessao;
        private readonly TextBox codigo = new TextBox { MaxLength = 30, Width = 115, AccessibleName = "Código" };
        private readonly TextBox nome = new TextBox { MaxLength = 120, Width = 260, AccessibleName = "Nome" };
        private readonly NumericUpDown preco = new NumericUpDown
        {
            DecimalPlaces = 2,
            Maximum = 9999999999.99M,
            ThousandsSeparator = true,
            Width = 145,
            AccessibleName = "Preço"
        };
        private readonly DataGridView lista = new DataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = Color.FromArgb(246, 246, 242),
            BorderStyle = BorderStyle.FixedSingle,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            RowHeadersVisible = false,
            AccessibleName = "Produtos cadastrados"
        };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoSize = true };
        private int? produtoId;
        private readonly ComboBox categoria = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Categoria" };
        private readonly ComboBox unidade = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Unidade" };

        public Produtos(Sessao sessao)
        {
            this.sessao = sessao;
            Text = "Produtos";
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(800, 490);
            MinimumSize = new Size(710, 360);
            Font = new Font("Segoe UI", 10F);
            BackColor = Color.FromArgb(246, 246, 242);
            ForeColor = Color.FromArgb(27, 33, 48);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20),
                ColumnCount = 1,
                RowCount = 4
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var campos = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            AdicionarCampo(campos, "Código", codigo);
            AdicionarCampo(campos, "Nome", nome);
            AdicionarCampo(campos, "Preço", preco);
            AdicionarCampo(campos, "Categoria", categoria);
            AdicionarCampo(campos, "Unidade", unidade);
            var acoes = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            var salvar = new Guna2GradientButton
            {
                Text = "Salvar",
                Width = 105,
                Height = 34,
                FillColor = Color.RoyalBlue,
                FillColor2 = Color.FromArgb(0, 0, 64),
                ForeColor = Color.White,
                BorderRadius = 6
            };
            var novo = new Button { Text = "Novo produto", AutoSize = true, Height = 34 };
            var editar = new Button { Text = "Editar selecionado", AutoSize = true, Height = 34 };
            salvar.Enabled = novo.Enabled = editar.Enabled = sessao.PodeOperar;
            categoria.Enabled = unidade.Enabled = sessao.PodeOperar;
            codigo.ReadOnly = nome.ReadOnly = preco.ReadOnly = !sessao.PodeOperar;
            acoes.Controls.AddRange(new Control[] { salvar, novo, editar });
            layout.Controls.Add(campos, 0, 0);
            layout.Controls.Add(acoes, 0, 1);
            layout.Controls.Add(lista, 0, 2);
            layout.Controls.Add(status, 0, 3);
            Controls.Add(layout);

            salvar.Click += (sender, args) => Salvar();
            novo.Click += (sender, args) => LimparCampos();
            editar.Click += (sender, args) => EditarSelecionado();
            lista.CellDoubleClick += (sender, args) =>
            {
                if (sessao.PodeOperar && args.RowIndex >= 0) EditarSelecionado();
            };
            Shown += (sender, args) => CarregarProdutos();
        }

        private static void AdicionarCampo(FlowLayoutPanel container, string titulo, Control entrada)
        {
            var campo = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 12, 8)
            };
            campo.Controls.Add(new Label { Text = titulo, AutoSize = true });
            campo.Controls.Add(entrada);
            container.Controls.Add(campo);
        }

        private void CarregarProdutos()
        {
            try
            {
                var tabela = new DataTable();
                using (var connection = new SqlConnection(Acesso.Conexao))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    using (var command = new SqlCommand(
                        "SELECT Id, Codigo, Nome, Preco, Categoria, Unidade FROM dbo.Produtos ORDER BY Nome, Codigo", connection, transaction))
                    using (var adapter = new SqlDataAdapter(command))
                    {
                        Acesso.ExigirConsulta(sessao, connection, transaction);
                        adapter.Fill(tabela);
                        var categorias = new DataTable();
                        var unidades = new DataTable();
                        command.CommandText = "SELECT Nome FROM dbo.Categorias ORDER BY Nome";
                        adapter.Fill(categorias);
                        command.CommandText = "SELECT Sigla, Sigla + ' - ' + Nome AS Descricao FROM dbo.Unidades ORDER BY Sigla";
                        adapter.Fill(unidades);
                        transaction.Commit();
                        categoria.DisplayMember = categoria.ValueMember = "Nome";
                        categoria.DataSource = categorias;
                        unidade.DisplayMember = "Descricao";
                        unidade.ValueMember = "Sigla";
                        unidade.DataSource = unidades;
                        categoria.SelectedValue = "Geral";
                        unidade.SelectedValue = "UN";
                    }
                }
                lista.DataSource = tabela;
                lista.Columns["Id"].Visible = false;
                lista.Columns["Codigo"].HeaderText = "Código";
                lista.Columns["Preco"].HeaderText = "Preço";
                lista.Columns["Preco"].DefaultCellStyle.Format = "N2";
                status.Text = tabela.Rows.Count + " produto(s) cadastrado(s)";
            }
            catch (SecurityException ex)
            {
                lista.DataSource = null;
                status.Text = ex.Message;
            }
            catch (SqlException ex)
            {
                status.Text = ex.Number == 208
                    ? "A tabela de produtos precisa ser preparada com o script SQL/produtos.sql."
                    : "Não foi possível carregar os produtos.";
            }
        }

        private void EditarSelecionado()
        {
            var produto = lista.CurrentRow?.DataBoundItem as DataRowView;
            if (produto == null)
            {
                status.Text = "Selecione um produto na lista.";
                return;
            }
            produtoId = (int)produto["Id"];
            codigo.Text = (string)produto["Codigo"];
            nome.Text = (string)produto["Nome"];
            preco.Value = (decimal)produto["Preco"];
            categoria.SelectedValue = (string)produto["Categoria"];
            unidade.SelectedValue = (string)produto["Unidade"];
            status.Text = "Editando " + codigo.Text;
            nome.Focus();
        }

        private void LimparCampos()
        {
            produtoId = null;
            codigo.Clear();
            nome.Clear();
            preco.Value = 0;
            categoria.SelectedValue = "Geral";
            unidade.SelectedValue = "UN";
            status.Text = "Novo produto";
            codigo.Focus();
        }

        private void Salvar()
        {
            if (string.IsNullOrWhiteSpace(codigo.Text) || string.IsNullOrWhiteSpace(nome.Text))
            {
                status.Text = "Preencha o código e o nome do produto.";
                return;
            }

            if (!(categoria.SelectedValue is string categoriaAtual) || !(unidade.SelectedValue is string unidadeAtual))
            {
                status.Text = "Selecione a categoria e a unidade do produto.";
                return;
            }
            try
            {
                using (var connection = new SqlConnection(Acesso.Conexao))
                {
                    connection.Open();
                    using (var transaction = connection.BeginTransaction())
                    using (var command = new SqlCommand("dbo.SalvarProduto", connection, transaction))
                    {
                        Acesso.ExigirOperacao(sessao, connection, transaction);
                        command.CommandType = CommandType.StoredProcedure;
                        command.Parameters.Add("@categoria", SqlDbType.NVarChar, 80).Value = categoriaAtual;
                        command.Parameters.Add("@unidade", SqlDbType.NVarChar, 10).Value = unidadeAtual;
                        command.Parameters.Add("@codigo", SqlDbType.NVarChar, 30).Value = codigo.Text.Trim();
                        command.Parameters.Add("@nome", SqlDbType.NVarChar, 120).Value = nome.Text.Trim();
                        var parametroPreco = command.Parameters.Add("@preco", SqlDbType.Decimal);
                        parametroPreco.Precision = 12;
                        parametroPreco.Scale = 2;
                        parametroPreco.Value = preco.Value;
                        command.Parameters.Add("@id", SqlDbType.Int).Value = (object)produtoId ?? DBNull.Value;

                        if (!(command.ExecuteScalar() is int id))
                        {
                            status.Text = "O produto selecionado já não está disponível.";
                            return;
                        }

                        Acesso.Auditar(sessao, connection, transaction,
                            produtoId.HasValue ? "produto.atualizar" : "produto.criar", id);
                        transaction.Commit();
                    }
                }
            }
            catch (SecurityException ex)
            {
                status.Text = ex.Message;
                return;
            }
            catch (SqlException ex)
            {
                status.Text = ex.Number == 2601 || ex.Number == 2627
                    ? "Já existe um produto com esse código."
                    : ex.Number == 50301 || ex.Number == 50302 ? ex.Message : "Não foi possível salvar o produto.";
                return;
            }

            LimparCampos();
            CarregarProdutos();
        }
    }
}
