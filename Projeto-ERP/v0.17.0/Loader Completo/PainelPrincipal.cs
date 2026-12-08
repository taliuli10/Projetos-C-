using System.Drawing;
using System.Windows.Forms;
using Guna.UI2.WinForms;

namespace Loader_Completo
{
    public sealed class PainelPrincipal : Form
    {
        private static readonly Color FundoTrabalho = Color.FromArgb(246, 246, 242);
        private static readonly Color AzulEscuro = Color.FromArgb(0, 0, 64);
        private static readonly Color TextoPrincipal = Color.FromArgb(27, 33, 48);

        internal PainelPrincipal(Sessao sessao)
        {
            Text = "Projeto ERP";
            Font = new Font("Segoe UI", 10F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1080, 680);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = FundoTrabalho;

            var faixaAzul = new Panel
            {
                Dock = DockStyle.Top,
                Height = 3,
                BackColor = Color.RoyalBlue
            };
            var cabecalho = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 69,
                BackColor = Color.FromArgb(15, 15, 15),
                Padding = new Padding(26, 0, 26, 0),
                ColumnCount = 2,
                RowCount = 1
            };
            cabecalho.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            cabecalho.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            cabecalho.Controls.Add(new Label
            {
                Text = "Projeto ERP",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = Padding.Empty
            }, 0, 0);

            var sair = new Guna2GradientButton
            {
                Text = "Sair da conta",
                AccessibleName = "Sair da conta",
                Size = new Size(132, 38),
                Anchor = AnchorStyles.Right,
                BorderRadius = 6,
                FillColor = Color.RoyalBlue,
                FillColor2 = AzulEscuro,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            sair.Click += (sender, args) => Close();
            cabecalho.Controls.Add(sair, 1, 0);

            var areaTrabalho = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = FundoTrabalho,
                Padding = new Padding(34, 28, 34, 28),
                ColumnCount = 1,
                RowCount = 3
            };
            areaTrabalho.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            areaTrabalho.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            areaTrabalho.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            areaTrabalho.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            areaTrabalho.Controls.Add(new Label
            {
                Text = "Área de trabalho",
                Font = new Font("Segoe UI", 25F, FontStyle.Bold),
                ForeColor = TextoPrincipal,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            }, 0, 0);
            areaTrabalho.Controls.Add(new Label
            {
                Text = "Olá, " + sessao.Nome + ".",
                ForeColor = Color.FromArgb(75, 86, 103),
                Dock = DockStyle.Top,
                AutoSize = true,
                UseMnemonic = false,
                Margin = Padding.Empty
            }, 0, 1);

            var modulos = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true,
                Margin = new Padding(0, 20, 0, 0)
            };
            var cadastros = Grupo(modulos, "Cadastros");
            Atalho(cadastros, "Produtos", () =>
            {
                using (var tela = new Produtos(sessao)) tela.ShowDialog(this);
            });
            AdicionarAtalho(cadastros, sessao, "Clientes e fornecedores");
            AdicionarAtalho(cadastros, sessao, "Categorias e unidades");
            AdicionarAtalho(cadastros, sessao, "Empresas");
            AdicionarAtalho(cadastros, sessao, "Filiais");

            var comercial = Grupo(modulos, "Compras e vendas");
            if (sessao.PodeOperar) AdicionarAtalho(comercial, sessao, "Montar ordem");
            AdicionarAtalho(comercial, sessao, "Ordens");
            AdicionarAtalho(comercial, sessao, "Pedidos");
            AdicionarAtalho(comercial, sessao, "Devoluções");
            AdicionarAtalho(comercial, sessao, "Entregas");
            AdicionarAtalho(cadastros, sessao, "Transportadoras");

            var estoque = Grupo(modulos, "Estoque");
            AdicionarAtalho(estoque, sessao, "Estoque");
            AdicionarAtalho(estoque, sessao, "Inventário");
            AdicionarAtalho(estoque, sessao, "Movimentações");
            AdicionarAtalho(estoque, sessao, "Depósitos");

            var financeiro = Grupo(modulos, "Financeiro e fiscal");
            AdicionarAtalho(financeiro, sessao, "Financeiro");
            AdicionarAtalho(financeiro, sessao, "Caixa e bancos");
            AdicionarAtalho(financeiro, sessao, "Fiscal (simulação)");
            AdicionarAtalho(financeiro, sessao, "Relatórios");

            var sistema = Grupo(modulos, "Sistema");
            Atalho(sistema, "Operações", () =>
            {
                using (var tela = new Operacao(sessao)) tela.ShowDialog(this);
            });
            if (sessao.Perfil == "administrador") AdicionarAtalho(sistema, sessao, "Usuários");
            areaTrabalho.Controls.Add(modulos, 0, 2);

            Controls.Add(areaTrabalho);
            Controls.Add(faixaAzul);
            Controls.Add(cabecalho);
        }

        private static FlowLayoutPanel Grupo(FlowLayoutPanel area, string nome)
        {
            var grupo = new GroupBox
            {
                Text = nome, ForeColor = TextoPrincipal, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 6, 10, 10), Margin = new Padding(0, 0, 14, 14)
            };
            var coluna = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Fill,
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            grupo.Controls.Add(coluna);
            area.Controls.Add(grupo);
            return coluna;
        }

        private static void Atalho(FlowLayoutPanel grupo, string nome, System.Action abrir)
        {
            var botao = new Guna2GradientButton
            {
                Text = nome, AccessibleName = nome, Size = new Size(180, 36),
                BorderRadius = 6, FillColor = Color.RoyalBlue, FillColor2 = AzulEscuro,
                ForeColor = Color.White, Font = new Font("Segoe UI", 10F, FontStyle.Bold), Cursor = Cursors.Hand
            };
            botao.Click += (s, e) => abrir();
            grupo.Controls.Add(botao);
        }

        private void AdicionarAtalho(FlowLayoutPanel grupo, Sessao sessao, string nome)
        {
            Atalho(grupo, nome, () =>
            {
                using (var tela = new Operacao(sessao))
                {
                    tela.SelecionarAba(nome);
                    tela.ShowDialog(this);
                }
            });
        }
    }
}
