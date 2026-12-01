using System;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace Loader_Completo
{
    internal sealed class Produtos : Form
    {
        private const string Conexao = @"Server=(localdb)\MSSQLLocalDB; Database=SistemaLogin; Integrated Security=True; TrustServerCertificate=True;";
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

        public Produtos()
        {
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
                if (args.RowIndex >= 0) EditarSelecionado();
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
                using (var adapter = new SqlDataAdapter(
                    "SELECT Id, Codigo, Nome, Preco FROM dbo.Produtos ORDER BY Nome, Codigo", Conexao))
                {
                    adapter.Fill(tabela);
                }
                lista.DataSource = tabela;
                lista.Columns["Id"].Visible = false;
                lista.Columns["Codigo"].HeaderText = "Código";
                lista.Columns["Preco"].HeaderText = "Preço";
                lista.Columns["Preco"].DefaultCellStyle.Format = "N2";
                status.Text = tabela.Rows.Count + " produto(s) cadastrado(s)";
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
            status.Text = "Editando " + codigo.Text;
            nome.Focus();
        }

        private void LimparCampos()
        {
            produtoId = null;
            codigo.Clear();
            nome.Clear();
            preco.Value = 0;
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

            string consulta = produtoId.HasValue
                ? "UPDATE dbo.Produtos SET Codigo = @codigo, Nome = @nome, Preco = @preco WHERE Id = @id"
                : "INSERT INTO dbo.Produtos (Codigo, Nome, Preco) VALUES (@codigo, @nome, @preco)";
            try
            {
                using (var connection = new SqlConnection(Conexao))
                using (var command = new SqlCommand(consulta, connection))
                {
                    command.Parameters.Add("@codigo", SqlDbType.NVarChar, 30).Value = codigo.Text.Trim();
                    command.Parameters.Add("@nome", SqlDbType.NVarChar, 120).Value = nome.Text.Trim();
                    var parametroPreco = command.Parameters.Add("@preco", SqlDbType.Decimal);
                    parametroPreco.Precision = 12;
                    parametroPreco.Scale = 2;
                    parametroPreco.Value = preco.Value;
                    if (produtoId.HasValue)
                    {
                        command.Parameters.Add("@id", SqlDbType.Int).Value = produtoId.Value;
                    }
                    connection.Open();
                    if (command.ExecuteNonQuery() != 1)
                    {
                        status.Text = "O produto selecionado já não está disponível.";
                        return;
                    }
                }
            }
            catch (SqlException ex)
            {
                status.Text = ex.Number == 2601 || ex.Number == 2627
                    ? "Já existe um produto com esse código."
                    : "Não foi possível salvar o produto.";
                return;
            }

            LimparCampos();
            CarregarProdutos();
        }
    }
}
