using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.UI.WebControls.WebParts;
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
            // Liga a tela de login com a de registro.
            Registro registroForm = new Registro();
            this.Hide();
            registroForm.Show();

        }

        private void log_Click(object sender, EventArgs e)
        {
            SplashScreen splashScreen = new SplashScreen();
            this.Hide();
            splashScreen.Show();


            {
                string user = guna2TextBox1.Text;
                string pass = guna2TextBox2.Text;

                string connectionString = @"Server=(localdb)\MSSQLLocalDB; Database=SistemaLogin; Integrated Security=True; TrustServerCertificate=True;";

                // O comando agora é SELECT para buscar os dados
                string query = "SELECT COUNT(*) FROM Usuarios WHERE usuario = @user AND senha = @pass";

                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    try
                    {
                        connection.Open();
                        SqlCommand command = new SqlCommand(query, connection);
                        command.Parameters.AddWithValue("@user", user);
                        command.Parameters.AddWithValue("@pass", pass);

                        int count = (int)command.ExecuteScalar(); // Pega o resultado do SELECT COUNT

                        if (count > 0)
                        {
                            MessageBox.Show("Bem-vindo ao sistema!");
                            // Aqui você abriria o seu Painel Principal
                            // FormPainel painel = new FormPainel();
                            // painel.Show();
                            // this.Hide();
                        }
                        else
                        {
                            MessageBox.Show("Usuário ou senha incorretos.");
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Erro ao autenticar: " + ex.Message);
                    }
                }
            }
        }
    }
}
