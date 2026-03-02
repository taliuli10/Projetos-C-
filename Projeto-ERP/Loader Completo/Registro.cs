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
using System.Windows.Forms;

namespace Loader_Completo
{
    public partial class Registro : Form
    {
        public Registro()
        {
            InitializeComponent();
        }

        private void guna2PictureBox2_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void guna2HtmlLabel1_Click(object sender, EventArgs e)
        {
            // Liga a tela de registro com a de login.
            Login loginForm = new Login();
            this.Hide();
            loginForm.Show();
        }

        private void guna2GradientButton1_Click(object sender, EventArgs e)
        {
            Registro registroForm = new Registro();
            registroForm.Show();

            // 1. Pegando os dados 
            string user = guna2TextBox1.Text;
            string pass = guna2TextBox2.Text;
            string nome = guna2TextBox4.Text;

            // 2. String de conexão 
            string connectionString = @"Server=(localdb)\MSSQLLocalDB; Database=SistemaLogin; Integrated Security=True; TrustServerCertificate=True;";

            // 3. Query 
            string query = "INSERT INTO Usuarios (nomeUsuario, usuario, senha) VALUES (@Nome, @Usuario, @Senha)";

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                try
                {
                    connection.Open();
                    SqlCommand comando = new SqlCommand(query, connection);

                    //  Liga o que foi digitado ao comando SQL
                    comando.Parameters.AddWithValue("@Nome", nome);
                    comando.Parameters.AddWithValue("@Usuario", user);
                    comando.Parameters.AddWithValue("@Senha", pass);

                    comando.ExecuteNonQuery();
                    MessageBox.Show("Usuário registrado com sucesso!");
                }
                catch (Exception ex)
                {
                    //  Mostra exatamente qual o erro se algo falhar
                    MessageBox.Show("Erro ao conectar: " + ex.Message);
                }
            }
        }
    }
}
