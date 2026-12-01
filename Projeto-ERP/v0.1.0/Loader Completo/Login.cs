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
            string usuario = guna2TextBox1.Text;
            string senha = guna2TextBox2.Text;
            string nomeUsuario;
            const string conexao = @"Server=(localdb)\MSSQLLocalDB; Database=SistemaLogin; Integrated Security=True; TrustServerCertificate=True;";
            const string consulta = "SELECT COALESCE(NULLIF(nomeUsuario, ''), usuario) FROM Usuarios WHERE usuario = @user AND senha = @pass";

            try
            {
                using (var connection = new SqlConnection(conexao))
                using (var command = new SqlCommand(consulta, connection))
                {
                    command.Parameters.AddWithValue("@user", usuario);
                    command.Parameters.AddWithValue("@pass", senha);
                    connection.Open();
                    nomeUsuario = command.ExecuteScalar() as string;
                }
            }
            catch (SqlException ex)
            {
                MessageBox.Show(this, "Erro ao autenticar: " + ex.Message, "Projeto ERP",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            if (nomeUsuario == null)
            {
                MessageBox.Show(this, "Usuário ou senha incorretos.", "Projeto ERP",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                guna2TextBox2.Focus();
                return;
            }

            guna2TextBox2.Clear();
            Hide();
            try
            {
                using (var painel = new PainelPrincipal(nomeUsuario))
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
