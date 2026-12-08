[CmdletBinding()]
param(
    [ValidateLength(1, 50)]
    [string] $AdministradorInicial
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data

$conexao = [System.Data.SqlClient.SqlConnection]::new(
    'Server=(localdb)\MSSQLLocalDB; Database=master; Integrated Security=True; TrustServerCertificate=True;')
try {
    $conexao.Open()
    foreach ($arquivo in 'acesso.sql', 'produtos.sql', 'operacao.sql', 'estoque.sql', 'inventario.sql', 'catalogo.sql', 'fiscal-demo.sql', 'tesouraria.sql', 'ordens.sql', 'devolucoes.sql', 'cotacoes.sql', 'filiais.sql', 'parcelas.sql', 'centros.sql', 'margem.sql', 'transporte.sql') {
        $conteudo = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot $arquivo)
        foreach ($lote in ($conteudo -split '(?im)^\s*GO[ \t]*\r?$')) {
            if (-not $lote.Trim()) { continue }
            $comando = $conexao.CreateCommand()
            try {
                $comando.CommandText = $lote
                [void]$comando.ExecuteNonQuery()
            }
            finally { $comando.Dispose() }
        }
    }

    if ($PSBoundParameters.ContainsKey('AdministradorInicial')) {
        $conexao.ChangeDatabase('SistemaLogin')
        $transacao = $conexao.BeginTransaction()
        $comando = $conexao.CreateCommand()
        try {
            $comando.Transaction = $transacao
            $comando.Parameters.Add('@nome',[System.Data.SqlDbType]::VarChar,50).Value = $AdministradorInicial.Trim()
            $comando.CommandText = 'SELECT senha FROM dbo.Usuarios WITH (UPDLOCK, ROWLOCK) WHERE usuario=@nome;'
            $senhaLegada = $comando.ExecuteScalar() -as [string]
            if ($senhaLegada -and -not $senhaLegada.StartsWith('pbkdf2-sha256$', [StringComparison]::Ordinal)) {
                $salt = [byte[]]::new(16)
                $random = [Security.Cryptography.RandomNumberGenerator]::Create()
                try { $random.GetBytes($salt) }
                finally { $random.Dispose() }
                $derivador = [Security.Cryptography.Rfc2898DeriveBytes]::new(
                    $senhaLegada, $salt, 600000, [Security.Cryptography.HashAlgorithmName]::SHA256)
                try {
                    $hash = 'pbkdf2-sha256$600000$' + [Convert]::ToBase64String($salt) + '$' +
                        [Convert]::ToBase64String($derivador.GetBytes(32))
                }
                finally {
                    $derivador.Dispose()
                    $senhaLegada = $null
                }
                $comando.Parameters.Add('@hash',[System.Data.SqlDbType]::VarChar,255).Value = $hash
                $comando.CommandText = 'UPDATE dbo.Usuarios SET senha=@hash WHERE usuario=@nome;'
                [void]$comando.ExecuteNonQuery()
            }
            $comando.CommandText = @'
SET XACT_ABORT ON;
SET NOCOUNT ON;
DECLARE @existente int, @usuario int;
SELECT @existente = id FROM dbo.Usuarios WITH (UPDLOCK, HOLDLOCK)
    WHERE nivelAcesso='administrador';
SELECT @usuario = id FROM dbo.Usuarios WHERE usuario=@nome AND senha LIKE 'pbkdf2-sha256$%';
IF @usuario IS NULL
    THROW 50010, 'Cadastre a conta no ERP antes de definir o administrador.', 1;
IF @existente IS NOT NULL AND @existente <> @usuario
    THROW 50011, 'O banco já possui um administrador.', 1;
IF @existente IS NULL
BEGIN
    UPDATE dbo.Usuarios SET nivelAcesso='administrador' WHERE id=@usuario;
    INSERT dbo.Auditoria(UsuarioId,Acao,Referencia) VALUES(@usuario,'usuario.administrador_inicial',@usuario);
END;
'@
            [void]$comando.ExecuteNonQuery()
            $transacao.Commit()
            Write-Output 'Administrador inicial configurado.'
        }
        finally {
            $comando.Dispose()
            $transacao.Dispose()
        }
    }
    Write-Output 'Base LocalDB do ERP preparada.'
}
finally { $conexao.Dispose() }
