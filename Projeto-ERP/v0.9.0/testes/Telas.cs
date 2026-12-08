using System;
using System.Data.SqlClient;
using System.Reflection;
using System.Windows.Forms;

internal static class Telas
{
    [STAThread]
    private static void Main(string[] args)
    {
        var app = Assembly.LoadFrom(args[0]);
        var tipoSessao = app.GetType("Loader_Completo.Sessao", true);
        var tipoTela = app.GetType("Loader_Completo.Operacao", true);
        using (var conexao = new SqlConnection(System.Configuration.ConfigurationManager.ConnectionStrings["ERP"].ConnectionString))
        {
            conexao.Open();
            foreach (string perfil in new[] { "usuario", "operador", "administrador" })
            {
                int id;
                using (var c = conexao.CreateCommand())
                {
                    c.CommandText = "INSERT dbo.Usuarios(usuario,senha,nivelAcesso) OUTPUT inserted.Id VALUES(@usuario,'conta de teste inativa',@perfil)";
                    c.Parameters.AddWithValue("@usuario", "teste_tela_" + perfil);
                    c.Parameters.AddWithValue("@perfil", perfil);
                    id = (int)c.ExecuteScalar();
                }
                var sessao = Activator.CreateInstance(tipoSessao, id, "Teste", perfil);
                using (var tela = (Form)Activator.CreateInstance(tipoTela, sessao))
                {
                    tela.Opacity = 0;
                    tela.ShowInTaskbar = false;
                    tela.Show();
                    tipoTela.GetMethod("Recarregar", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(tela, null);
                    var abas = (TabControl)tipoTela.GetField("abas", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tela);
                    bool financeiro = false, devolucoes = false, usuarios = false;
                    foreach (TabPage pagina in abas.TabPages)
                    {
                        abas.SelectedTab = pagina;
                        Application.DoEvents();
                        if (pagina.Text == "Usuários") usuarios = true;
                        if (pagina.Text == "Financeiro") financeiro = true;
                        if (pagina.Text != "Devoluções") continue;
                        devolucoes = true;
                        bool botaoEncontrado = false;
                        foreach (Control grupo in pagina.Controls)
                        foreach (Control c in grupo.Controls)
                        {
                            if (c.Text != "Registrar devolução") continue;
                            botaoEncontrado = true;
                            if (c.Enabled != (perfil != "usuario")) throw new Exception("Permissão de devolução incorreta.");
                        }
                        if (!botaoEncontrado) throw new Exception("Ação de devolução ausente.");
                    }
                    if (!financeiro || !devolucoes || usuarios != (perfil == "administrador"))
                        throw new Exception("Navegação incorreta para " + perfil);
                }
            }
        }
    }
}
