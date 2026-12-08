using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataGridView catalogo = NovaGrade();
        private readonly ComboBox tipoCatalogo = NovaLista();
        private readonly TextBox nomeCatalogo = new TextBox { Width = 200, MaxLength = 80 };
        private readonly TextBox sigla = new TextBox { Width = 90, MaxLength = 10, CharacterCasing = CharacterCasing.Upper };

        private void AdicionarAbaCatalogo()
        {
            tipoCatalogo.Items.AddRange(new[] { "Categoria", "Unidade" });
            tipoCatalogo.SelectedIndex = 0;
            sigla.Enabled = false;
            tipoCatalogo.SelectedIndexChanged += (s, e) => sigla.Enabled = tipoCatalogo.SelectedIndex == 1;
            var campos = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Enabled = sessao.PodeOperar };
            AdicionarCampo(campos, "Tipo de cadastro", tipoCatalogo);
            AdicionarCampo(campos, "Nome", nomeCatalogo);
            AdicionarCampo(campos, "Sigla da unidade", sigla);
            AdicionarAba("Categorias e unidades", catalogo, campos, Botao("Cadastrar", CadastrarCatalogo));
        }

        private void CadastrarCatalogo()
        {
            bool unidade = tipoCatalogo.SelectedIndex == 1;
            string nomeNovo = nomeCatalogo.Text.Trim();
            string siglaNova = sigla.Text.Trim().ToUpperInvariant();
            if (nomeNovo.Length == 0 || (unidade && siglaNova.Length == 0))
                throw new InvalidOperationException("Informe o nome e, para uma unidade, a sigla.");
            try
            {
                Gravar(unidade ? "unidade.criar" : "categoria.criar", command =>
                {
                    command.CommandText = unidade
                        ? "INSERT dbo.Unidades(Sigla,Nome) OUTPUT inserted.Id VALUES(@sigla,@nome)"
                        : "INSERT dbo.Categorias(Nome) OUTPUT inserted.Id VALUES(@nome)";
                    if (unidade) command.Parameters.Add("@sigla", SqlDbType.NVarChar, 10).Value = siglaNova;
                    command.Parameters.Add("@nome", SqlDbType.NVarChar, 80).Value = nomeNovo;
                    return (int)command.ExecuteScalar();
                });
            }
            catch (SqlException ex) when (ex.Number == 2601 || ex.Number == 2627)
            {
                throw new InvalidOperationException(unidade ? "Essa sigla já está cadastrada." : "Essa categoria já está cadastrada.");
            }
            nomeCatalogo.Clear();
            sigla.Clear();
        }
    }
}
