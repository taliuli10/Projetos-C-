using System;
using System.Data.SqlClient;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

internal static class Telas
{
    private static IEnumerable<Control> Descendentes(Control pai)
    {
        foreach (Control filho in pai.Controls)
        {
            yield return filho;
            foreach (Control neto in Descendentes(filho)) yield return neto;
        }
    }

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
                    var seletor=(ComboBox)tipoTela.GetField("tipoRelatorio",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(tela);
                    for (int indice=0;indice<seletor.Items.Count;indice++)
                    {
                        seletor.SelectedIndex=indice;
                        var dados=(System.Data.DataTable)tipoTela.GetMethod("ResumoDoPeriodo",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(tela,null);
                        if (dados.Columns.Count<2) throw new Exception("Relatório incompleto.");
                    }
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
                    using (var painel = (Form)Activator.CreateInstance(app.GetType("Loader_Completo.PainelPrincipal"),
                        BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { sessao }, null))
                    {
                        painel.Opacity = 0;
                        painel.ShowInTaskbar = false;
                        painel.Show();
                        int atalhos = 0;
                        foreach (var controle in Descendentes(painel))
                        {
                            if (controle.GetType().Name != "Guna2GradientButton" || controle.Text == "Sair da conta"
                                || controle.Text == "Produtos" || controle.Text == "Operações") continue;
                            tipoTela.GetMethod("SelecionarAba", BindingFlags.Instance | BindingFlags.NonPublic)
                                .Invoke(tela,new object[] {controle.Text});
                            if (abas.SelectedTab.Text != controle.Text || controle.Width < 100 || controle.Height < 25)
                                throw new Exception("Atalho inválido: " + controle.Text);
                            atalhos++;
                        }
                        if (atalhos < 10) throw new Exception("Atalhos principais ausentes.");
                    }
                }
            }
        }
    }
}
