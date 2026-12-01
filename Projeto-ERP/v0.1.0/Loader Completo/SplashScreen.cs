using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Loader_Completo
{
    public partial class SplashScreen : Form
    {
        public SplashScreen()
        {
            InitializeComponent();
        }

        private void timer1_Tick(object sender, EventArgs e)
        {
            guna2ProgressBar1.Value += 2;

            // Atualiza o texto do label para mostrar o progresso
            guna2HtmlLabel1.Text = "Loading... " + guna2ProgressBar1.Value.ToString() + "%";


            if (guna2ProgressBar1.Value >= 100)
            {
                // Quando chega a 100% desliga o timer e fecha o SplashScreen.
                // O Program.Main exibirá a tela de Login em seguida.
                timer1.Enabled = false;
                this.Close();
            }
        }

        private void guna2ProgressBar1_ValueChanged(object sender, EventArgs e)
        {

        }

        private void guna2HtmlLabel1_Click(object sender, EventArgs e)
        {

        }
    }
}
