using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Exibe o SplashScreen primeiro como diálogo. Quando ele fechar, abre o Login.
            using (var splash = new SplashScreen())
            {
                splash.ShowDialog();
            }

            Application.Run(new Login());
        }
    }
}
