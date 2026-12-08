using System;
using System.Data;
using System.Data.SqlClient;
using System.Windows.Forms;

namespace Loader_Completo
{
    internal sealed partial class Operacao
    {
        private readonly DataGridView empresas = NovaGrade(), filiais = NovaGrade();
        private readonly ComboBox empresaFilial = NovaLista(), filialDeposito = NovaLista(), ufFilial = NovaLista();
        private readonly TextBox nomeEmpresa = new TextBox { MaxLength=120, Width=220 };
        private readonly TextBox nomeFilial = new TextBox { MaxLength=80 };
        private readonly TextBox municipioFilial = new TextBox { MaxLength=80 };

        private void AdicionarOrganizacao()
        {
            var empresa = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, Enabled=sessao.PodeOperar };
            AdicionarCampo(empresa,"Nome da empresa",nomeEmpresa);
            AdicionarAba("Empresas",empresas,empresa,Botao("Cadastrar empresa",()=>SalvarOrganizacao(false)));
            var filial = new FlowLayoutPanel { Dock=DockStyle.Top, AutoSize=true, Enabled=sessao.PodeOperar };
            ufFilial.Items.AddRange("AC AL AM AP BA CE DF ES GO MA MG MS MT PA PB PE PI PR RJ RN RO RR RS SC SE SP TO".Split(' '));
            ufFilial.SelectedItem="ES";
            AdicionarCampo(filial,"Empresa",empresaFilial);
            AdicionarCampo(filial,"Nome da filial",nomeFilial);
            AdicionarCampo(filial,"Município",municipioFilial);
            AdicionarCampo(filial,"UF",ufFilial);
            AdicionarAba("Filiais",filiais,filial,Botao("Cadastrar filial",()=>SalvarOrganizacao(true)));
        }

        private void CarregarOrganizacao()
        {
            const string consulta="SELECT Id,Nome FROM dbo.Empresas ORDER BY Nome";
            empresas.DataSource=Consultar(consulta);
            CarregarLista(empresaFilial,consulta);
            CarregarLista(filialDeposito,@"SELECT f.Id,CONCAT(e.Nome,' / ',f.Nome) AS Nome FROM dbo.Filiais f
                JOIN dbo.Empresas e ON e.Id=f.EmpresaId ORDER BY e.Nome,f.Nome");
            filiais.DataSource=Consultar(@"SELECT f.Id,e.Nome AS Empresa,f.Nome AS Filial,f.Municipio AS Município,f.UF
                FROM dbo.Filiais f JOIN dbo.Empresas e ON e.Id=f.EmpresaId ORDER BY e.Nome,f.Nome");
        }

        private void SalvarOrganizacao(bool filial)
        {
            string nomeNovo=(filial?nomeFilial:nomeEmpresa).Text.Trim();
            if (nomeNovo.Length==0 || (filial && (municipioFilial.Text.Trim().Length==0 || !(empresaFilial.SelectedValue is int))))
                throw new InvalidOperationException("Preencha os dados do cadastro.");
            try
            {
                Gravar(filial?"filial.criar":"empresa.criar",c=>{
                    c.CommandText=filial ? "INSERT dbo.Filiais(EmpresaId,Nome,Municipio,UF) OUTPUT inserted.Id VALUES(@empresa,@nome,@municipio,@uf)"
                        : "INSERT dbo.Empresas(Nome) OUTPUT inserted.Id VALUES(@nome)";
                    c.Parameters.Add("@nome",SqlDbType.NVarChar,filial?80:120).Value=nomeNovo;
                    if (filial)
                    {
                        c.Parameters.Add("@empresa",SqlDbType.Int).Value=empresaFilial.SelectedValue;
                        c.Parameters.Add("@municipio",SqlDbType.NVarChar,80).Value=municipioFilial.Text.Trim();
                        c.Parameters.Add("@uf",SqlDbType.Char,2).Value=ufFilial.Text;
                    }
                    return (int)c.ExecuteScalar();
                });
            }
            catch(SqlException ex) when(ex.Number==2601 || ex.Number==2627)
            {
                throw new InvalidOperationException("Esse nome já está cadastrado neste contexto.");
            }
            (filial?nomeFilial:nomeEmpresa).Clear();
            if(filial) municipioFilial.Clear();
        }
    }
}
