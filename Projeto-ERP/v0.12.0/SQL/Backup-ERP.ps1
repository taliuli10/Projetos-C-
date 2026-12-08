[CmdletBinding(DefaultParameterSetName='Backup')]
param(
    [Parameter(Mandatory,ParameterSetName='Backup')][string]$Pasta,
    [Parameter(ParameterSetName='Backup')][ValidatePattern('^[A-Za-z][A-Za-z0-9_]{0,90}$')][string]$Banco='SistemaLogin',
    [Parameter(Mandatory,ParameterSetName='Restaurar')][string]$RestaurarArquivo
)

$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Data
$conexao=[Data.SqlClient.SqlConnection]::new('Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=True;Pooling=False')
$comando=$conexao.CreateCommand()
$comando.CommandTimeout=0
try {
    $conexao.Open()
    if ($PSCmdlet.ParameterSetName -eq 'Backup') {
        $pastaDestino=(Get-Item -LiteralPath $Pasta -ErrorAction Stop)
        if (!$pastaDestino.PSIsContainer) { throw 'Selecione uma pasta existente.' }
        $arquivo=Join-Path $pastaDestino.FullName ($Banco+'_'+[datetime]::Now.ToString('yyyyMMdd_HHmmss')+'_'+[guid]::NewGuid().ToString('N')+'.bak')
        $comando.Parameters.Add('@b',[Data.SqlDbType]::NVarChar,128).Value=$Banco
        $comando.Parameters.Add('@arquivo',[Data.SqlDbType]::NVarChar,4000).Value=$arquivo
        $comando.CommandText='BACKUP DATABASE @b TO DISK=@arquivo WITH COPY_ONLY,CHECKSUM; RESTORE VERIFYONLY FROM DISK=@arquivo WITH CHECKSUM;'
        [void]$comando.ExecuteNonQuery()
        Write-Output $arquivo
        return
    }

    $arquivo=(Get-Item -LiteralPath $RestaurarArquivo -ErrorAction Stop).FullName
    $novoBanco='ERP_Restaurado_'+[guid]::NewGuid().ToString('N')
    $comando.Parameters.Add('@arquivo',[Data.SqlDbType]::NVarChar,4000).Value=$arquivo
    $comando.CommandText='RESTORE VERIFYONLY FROM DISK=@arquivo WITH CHECKSUM'
    [void]$comando.ExecuteNonQuery()
    $comando.CommandText="SELECT physical_name FROM sys.master_files WHERE database_id=DB_ID('master') AND file_id=1"
    $pastaDados=[IO.Path]::GetDirectoryName([string]$comando.ExecuteScalar())
    $comando.CommandText='RESTORE FILELISTONLY FROM DISK=@arquivo'
    $arquivos=[Data.DataTable]::new()
    $leitor=$comando.ExecuteReader()
    try { $arquivos.Load($leitor) } finally { $leitor.Dispose() }
    $destinos=@()
    foreach($linha in $arquivos.Rows) {
        if ($linha.Type -notin 'D','L') { throw 'O backup contém um tipo de arquivo incompatível com este ERP.' }
        $indice=$destinos.Count
        $extensao=if ($linha.Type -eq 'L') { 'ldf' } elseif ($indice -eq 0) { 'mdf' } else { 'ndf' }
        $destino=Join-Path $pastaDados ($novoBanco+'_'+$indice+'.'+$extensao)
        $comando.Parameters.Add("@origem$indice",[Data.SqlDbType]::NVarChar,128).Value=$linha.LogicalName
        $comando.Parameters.Add("@destino$indice",[Data.SqlDbType]::NVarChar,4000).Value=$destino
        $destinos+="MOVE @origem$indice TO @destino$indice"
    }
    $comando.Parameters.Add('@b',[Data.SqlDbType]::NVarChar,128).Value=$novoBanco
    $comando.CommandText='RESTORE DATABASE @b FROM DISK=@arquivo WITH CHECKSUM,RECOVERY,'+($destinos -join ',')
    [void]$comando.ExecuteNonQuery()
    $comando.CommandText="DBCC CHECKDB ([$novoBanco]) WITH NO_INFOMSGS;"
    try { [void]$comando.ExecuteNonQuery() }
    catch { throw "Restauração criada em $novoBanco. A verificação de integridade falhou. $($_.Exception.Message)" }
    Write-Output $novoBanco
} finally {
    $comando.Dispose()
    $conexao.Dispose()
}
