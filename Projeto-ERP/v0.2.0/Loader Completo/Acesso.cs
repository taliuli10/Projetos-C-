using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Security;
using System.Security.Cryptography;

namespace Loader_Completo
{
    internal sealed class Sessao
    {
        public int Id { get; }
        public string Nome { get; }
        public string Perfil { get; }

        public Sessao(int id, string nome, string perfil)
        {
            Id = id;
            Nome = nome;
            Perfil = perfil;
        }

        public bool PodeConsultar => Perfil == "usuario" || PodeOperar;
        public bool PodeOperar => Perfil == "operador" || Perfil == "administrador";
    }

    internal static class Acesso
    {
        internal static string Conexao => ConfigurationManager.ConnectionStrings["ERP"].ConnectionString;
        private const string Prefixo = "pbkdf2-sha256";
        private const int Iteracoes = 600000;
        private static readonly byte[] SaltSimulado = new byte[16];

        public static void Registrar(string usuario, string nome, string senha)
        {
            if (usuario.Length == 0 || usuario.Length > 50 || nome.Length == 0 || nome.Length > 255
                || senha.Length < 15 || senha.Length > 128)
            {
                throw new ArgumentException("Informe nome, usuário de até 50 caracteres e senha de 15 a 128 caracteres.");
            }

            string hash = GerarHash(senha);
            using (var connection = new SqlConnection(Conexao))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"INSERT dbo.Usuarios (usuario, nomeUsuario, senha, nivelAcesso)
VALUES (@usuario, @nome, @senha, 'pendente');";
                command.Parameters.Add("@usuario", SqlDbType.VarChar, 50).Value = usuario;
                command.Parameters.Add("@nome", SqlDbType.VarChar, 255).Value = nome;
                command.Parameters.Add("@senha", SqlDbType.VarChar, 255).Value = hash;
                connection.Open();
                command.ExecuteNonQuery();
            }
        }

        public static Sessao Autenticar(string usuario, string senha)
        {
            if (usuario.Length == 0 || usuario.Length > 50 || senha.Length == 0 || senha.Length > 255)
                return null;

            using (var connection = new SqlConnection(Conexao))
            {
                connection.Open();
                using (var transaction = connection.BeginTransaction())
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = @"SELECT id, COALESCE(NULLIF(nomeUsuario, ''), usuario),
nivelAcesso, senha, TentativasFalhas, BloqueadoAteUtc
FROM dbo.Usuarios WITH (UPDLOCK, ROWLOCK) WHERE usuario = @usuario;";
                    command.Parameters.Add("@usuario", SqlDbType.VarChar, 50).Value = usuario;
                    Sessao sessao = null;
                    string senhaSalva = null;
                    int tentativas = 0;
                    DateTime? bloqueadoAte = null;
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            sessao = new Sessao(reader.GetInt32(0), reader.GetString(1),
                                reader.IsDBNull(2) ? "" : reader.GetString(2));
                            senhaSalva = reader.GetString(3);
                            tentativas = reader.GetInt32(4);
                            bloqueadoAte = reader.IsDBNull(5) ? (DateTime?)null : reader.GetDateTime(5);
                        }
                    }

                    DateTime agora = DateTime.UtcNow;
                    if (sessao == null || bloqueadoAte > agora)
                    {
                        transaction.Commit();
                        Derivar(senha, SaltSimulado, Iteracoes);
                        return null;
                    }

                    bool legado = !senhaSalva.StartsWith(Prefixo + "$", StringComparison.Ordinal);
                    bool valida = ConferirSenha(senha, senhaSalva, legado);
                    if (bloqueadoAte.HasValue)
                        tentativas = 0;

                    command.Parameters.Clear();
                    command.Parameters.Add("@id", SqlDbType.Int).Value = sessao.Id;
                    if (valida)
                    {
                        command.CommandText = @"UPDATE dbo.Usuarios SET senha = @senha,
TentativasFalhas = 0, BloqueadoAteUtc = NULL WHERE id = @id;";
                        command.Parameters.Add("@senha", SqlDbType.VarChar, 255).Value =
                            legado ? GerarHash(senha) : senhaSalva;
                    }
                    else
                    {
                        tentativas++;
                        command.CommandText = @"UPDATE dbo.Usuarios SET TentativasFalhas = @tentativas,
BloqueadoAteUtc = @bloqueio WHERE id = @id;";
                        command.Parameters.Add("@tentativas", SqlDbType.Int).Value = tentativas;
                        command.Parameters.Add("@bloqueio", SqlDbType.DateTime2).Value =
                            tentativas >= 5 ? (object)agora.AddMinutes(15) : DBNull.Value;
                    }
                    command.ExecuteNonQuery();
                    Auditar(sessao, connection, transaction, valida && sessao.PodeConsultar
                        ? "acesso.entrar" : "acesso.negado", sessao.Id);
                    transaction.Commit();
                    return valida && sessao.PodeConsultar ? sessao : null;
                }
            }
        }

        public static void ExigirOperacao(Sessao sessao, SqlConnection connection, SqlTransaction transaction)
        {
            string perfil = PerfilAtual(sessao, connection, transaction);
            if (perfil != "operador" && perfil != "administrador")
                throw new SecurityException("Sua conta não tem permissão para gravar.");
        }

        public static void ExigirConsulta(Sessao sessao, SqlConnection connection, SqlTransaction transaction,
            bool administrativo = false)
        {
            string perfil = PerfilAtual(sessao, connection, transaction);
            if (perfil != "administrador" && (administrativo || (perfil != "operador" && perfil != "usuario")))
                throw new SecurityException("Sua conta não tem permissão para consultar estes dados.");
        }

        private static string PerfilAtual(Sessao sessao, SqlConnection connection, SqlTransaction transaction)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = @"SELECT nivelAcesso FROM dbo.Usuarios WITH (HOLDLOCK)
WHERE id = @id;";
                command.Parameters.Add("@id", SqlDbType.Int).Value = sessao.Id;
                return command.ExecuteScalar() as string;
            }
        }

        public static void Auditar(Sessao sessao, SqlConnection connection, SqlTransaction transaction,
            string acao, int referencia)
        {
            using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = @"INSERT dbo.Auditoria (UsuarioId, Acao, Referencia)
VALUES (@usuario, @acao, @referencia);";
                command.Parameters.Add("@usuario", SqlDbType.Int).Value = sessao.Id;
                command.Parameters.Add("@acao", SqlDbType.VarChar, 80).Value = acao;
                command.Parameters.Add("@referencia", SqlDbType.Int).Value = referencia;
                command.ExecuteNonQuery();
            }
        }

        private static string GerarHash(string senha)
        {
            var salt = new byte[16];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(salt);
            return string.Join("$", Prefixo, Iteracoes.ToString(CultureInfo.InvariantCulture),
                Convert.ToBase64String(salt), Convert.ToBase64String(Derivar(senha, salt, Iteracoes)));
        }

        private static bool ConferirSenha(string senha, string senhaSalva, bool legado)
        {
            if (legado)
            {
                Derivar(senha, SaltSimulado, Iteracoes);
                return string.Equals(senha, senhaSalva, StringComparison.Ordinal);
            }

            string[] partes = senhaSalva.Split('$');
            if (partes.Length != 4 || !int.TryParse(partes[1], NumberStyles.None,
                CultureInfo.InvariantCulture, out int iteracoes) || iteracoes < Iteracoes || iteracoes > 2000000)
                return false;

            try
            {
                byte[] salt = Convert.FromBase64String(partes[2]);
                byte[] esperado = Convert.FromBase64String(partes[3]);
                if (salt.Length != 16 || esperado.Length != 32)
                    return false;

                byte[] calculado = Derivar(senha, salt, iteracoes);
                int diferenca = 0;
                for (int i = 0; i < esperado.Length; i++)
                    diferenca |= esperado[i] ^ calculado[i];
                return diferenca == 0;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static byte[] Derivar(string senha, byte[] salt, int iteracoes)
        {
            using (var derivador = new Rfc2898DeriveBytes(senha, salt, iteracoes, HashAlgorithmName.SHA256))
                return derivador.GetBytes(32);
        }
    }
}
