using System;
using System.Data.SqlClient;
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
            Close();
        }

        private void guna2HtmlLabel1_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void guna2GradientButton1_Click(object sender, EventArgs e)
        {
            try
            {
                Acesso.Registrar(guna2TextBox1.Text.Trim(), guna2TextBox4.Text.Trim(), guna2TextBox2.Text);
                MessageBox.Show(this, "Cadastro enviado. Solicite ao administrador a liberação da conta.");
                Close();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(this, ex.Message);
            }
            catch (SqlException ex)
            {
                MessageBox.Show(this, ex.Number == 2601 || ex.Number == 2627
                    ? "Não foi possível usar esse nome de usuário."
                    : "Não foi possível salvar o cadastro.");
            }
        }
    }
}
