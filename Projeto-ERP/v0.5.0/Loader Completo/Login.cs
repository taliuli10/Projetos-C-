using System;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    public partial class Login : Form
    {
        public Login()
        {
            InitializeComponent();
        }

        private void Form1_Load(object sender, EventArgs e)
        {

        }

        private void guna2PictureBox2_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }


        private void guna2HtmlLabel1_Click(object sender, EventArgs e)
        {
            using (var registro = new Registro())
            {
                registro.ShowDialog(this);
            }
        }

        private void log_Click(object sender, EventArgs e)
        {
            Sessao sessao;
            try
            {
                sessao = Acesso.Autenticar(guna2TextBox1.Text.Trim(), guna2TextBox2.Text);
            }
            catch (SqlException)
            {
                MessageBox.Show(this, "Não foi possível acessar o banco. Confira se a atualização do ERP foi aplicada.", "Projeto ERP",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (sessao == null)
            {
                MessageBox.Show(this, "Não foi possível entrar. Confira os dados ou solicite a liberação da conta.", "Projeto ERP",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                guna2TextBox2.Focus();
                return;
            }

            guna2TextBox2.Clear();
            Hide();
            try
            {
                using (var painel = new PainelPrincipal(sessao))
                {
                    painel.ShowDialog();
                }
            }
            finally
            {
                Show();
                guna2TextBox2.Focus();
            }
        }
    }
}
