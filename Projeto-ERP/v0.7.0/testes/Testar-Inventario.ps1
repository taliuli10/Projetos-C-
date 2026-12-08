$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Data
$baseTeste = 'ERP_InventarioTeste_' + [guid]::NewGuid().ToString('N')
$conexao = [Data.SqlClient.SqlConnection]::new('Server=(localdb)\MSSQLLocalDB;Database=master;Integrated Security=True;Pooling=False')

function Executar([string]$sql) {
    $comando = $conexao.CreateCommand()
    try {
        $comando.CommandText = $sql
        return $comando.ExecuteScalar()
    } finally { $comando.Dispose() }
}

function Conferir($resultado, $esperado, [string]$etapa) {
    if ($resultado -ne $esperado) { throw "$etapa (recebido $resultado, esperado $esperado)" }
}

function EsperarErro([string]$sql, [int]$numero) {
    try { [void](Executar $sql) }
    catch [Data.SqlClient.SqlException] {
        if ($_.Exception.Number -ne $numero) { throw }
        return
    }
    throw "A operação deveria ter retornado o erro $numero."
}

$criada = $false
try {
    $conexao.Open()
    [void](Executar "CREATE DATABASE [$baseTeste]")
    $criada = $true
    $conexao.ChangeDatabase($baseTeste)
    $pastaSql = Join-Path (Split-Path -Parent $PSScriptRoot) 'SQL'
    foreach ($arquivo in 'acesso.sql','produtos.sql','operacao.sql','estoque.sql','inventario.sql','inventario.sql') {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql $arquivo) -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    [void](Executar "INSERT dbo.Produtos(Codigo,Nome,Preco) VALUES ('TESTE','Teste',2);
        INSERT dbo.Parceiros(Nome,Cliente,Fornecedor) VALUES ('Teste',1,1);")
    foreach ($vez in 1,2) {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql 'catalogo.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    foreach ($vez in 1,2) {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql 'fiscal-demo.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    EsperarErro 'EXEC dbo.EmitirDocumentoDemo 1' 50402
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Produtos WHERE Id=1 AND Categoria='Geral' AND Unidade='UN'") 1 'Migração de produto'
    [void](Executar "INSERT dbo.Unidades(Sigla,Nome) VALUES ('KG','Quilograma'); INSERT dbo.Categorias(Nome) VALUES ('Alimentos')")
    [void](Executar "EXEC dbo.SalvarProduto 1,'TESTE','Teste',2,'Alimentos','KG'")
    $id = Executar 'EXEC dbo.AbrirInventario 1,1'
    EsperarErro "EXEC dbo.SalvarProduto 1,'TESTE','Teste',2,'Alimentos','UN'" 50301
    Conferir (Executar "SELECT Unidade FROM dbo.Produtos WHERE Id=1") 'KG' 'Unidade de estoque preservada'
    EsperarErro "EXEC dbo.SalvarProduto NULL,'OUTRO','Outro',1,'Ausente','KG'" 547
    EsperarErro 'EXEC dbo.AbrirInventario 1,1' 50201
    EsperarErro "EXEC dbo.ConciliarInventario $id,-1" 50203
    [void](Executar "EXEC dbo.ConciliarInventario $id,10.750")
    EsperarErro "EXEC dbo.ConciliarInventario $id,30" 50202
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Inventarios i JOIN dbo.MovimentosEstoque m ON m.Id=i.MovimentoId
        WHERE i.Id=$id AND m.DestinoId=1 AND m.OrigemId IS NULL AND m.Quantidade=10.750") 1 'Ajuste de entrada'

    $id = Executar 'EXEC dbo.AbrirInventario 1,1'
    [void](Executar "INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento)
        VALUES ('V','aberto',1,1,1,4,2,GETDATE()); EXEC dbo.ProcessarPedido 1,'reservar';")
    EsperarErro "EXEC dbo.ConciliarInventario $id,11" 50204
    [void](Executar "EXEC dbo.CancelarInventario $id")
    EsperarErro "EXEC dbo.CancelarInventario $id" 50202
    EsperarErro "EXEC dbo.ConciliarInventario $id,0" 50202
    $id = Executar 'EXEC dbo.AbrirInventario 1,1'
    EsperarErro "EXEC dbo.ConciliarInventario $id,3.999" 50205
    [void](Executar "EXEC dbo.ConciliarInventario $id,7.125")
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.Estoque WHERE Saldo=7.125 AND Reservado=4') 1 'Reserva preservada'
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Inventarios i JOIN dbo.MovimentosEstoque m ON m.Id=i.MovimentoId
        WHERE i.Id=$id AND m.OrigemId=1 AND m.DestinoId IS NULL AND m.Quantidade=3.625") 1 'Ajuste de saída'
    $id = Executar 'EXEC dbo.AbrirInventario 1,1'
    [void](Executar "EXEC dbo.ConciliarInventario $id,7.125")
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.MovimentosEstoque') 2 'Contagem sem diferença'
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.Titulos') 0 'Inventário sem efeito financeiro'
    [void](Executar "EXEC dbo.ProcessarPedido 1,'concluir'")
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.Titulos WHERE Valor=8') 1 'Expedição e financeiro'
    $id = Executar 'EXEC dbo.AbrirInventario 1,1'
    [void](Executar "EXEC dbo.ConciliarInventario $id,0")
    Conferir (Executar 'SELECT Saldo FROM dbo.Estoque') 0 'Contagem física zero'
    [void](Executar "INSERT dbo.Depositos(Nome) VALUES ('Secundário')")
    $id = Executar 'EXEC dbo.AbrirInventario 1,2'
    [void](Executar 'EXEC dbo.DefinirMinimoEstoque 1,1,5')
    [void](Executar "BEGIN TRAN; EXEC dbo.ConciliarInventario $id,8; ROLLBACK;")
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Inventarios WHERE Id=$id AND Situacao='Aberto'") 1 'Rollback da conciliação'
    Conferir (Executar 'SELECT Saldo FROM dbo.Estoque WHERE DepositoId=2') 0 'Rollback do saldo'
    [void](Executar "EXEC dbo.ConciliarInventario $id,8")
    Conferir (Executar 'SELECT Saldo FROM dbo.Estoque WHERE DepositoId=1') 0 'Isolamento por depósito'
    $doc = Executar 'EXEC dbo.EmitirDocumentoDemo 1'
    EsperarErro 'EXEC dbo.EmitirDocumentoDemo 1' 50401
    EsperarErro "EXEC dbo.CancelarDocumentoDemo $doc,N' '" 50403
    [void](Executar "UPDATE dbo.Parceiros SET Nome='Outro'; EXEC dbo.CancelarDocumentoDemo $doc,N'Correção de teste'")
    EsperarErro "EXEC dbo.CancelarDocumentoDemo $doc,N'Repetido'" 50404
    Conferir (Executar "SELECT COUNT(*) FROM dbo.DocumentosDemonstracao WHERE Id=$doc AND Valor=8 AND Destinatario='Teste' AND Municipio=N'Vitória' AND CanceladoEm IS NOT NULL") 1 'Documento fictício e histórico'
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.Titulos WHERE Valor=8 AND BaixadoEm IS NULL') 1 'Cancelamento fiscal isolado'
    foreach ($vez in 1,2) {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql 'tesouraria.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    EsperarErro 'EXEC dbo.LiquidarTitulo 1,999' 50501
    [void](Executar 'EXEC dbo.LiquidarTitulo 1,2')
    EsperarErro 'EXEC dbo.LiquidarTitulo 1,1' 50004
    Conferir (Executar 'SELECT Valor FROM dbo.LancamentosTesouraria WHERE PedidoId=1 AND ContaId=2') 8 'Crédito da venda'
    [void](Executar "INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento) VALUES('C','aberto',1,1,1,3,5,GETDATE()); EXEC dbo.ProcessarPedido 2,'concluir'; EXEC dbo.LiquidarTitulo 2,2")
    Conferir (Executar 'SELECT SUM(Valor) FROM dbo.LancamentosTesouraria WHERE ContaId=2') -7 'Débito da compra'
    [void](Executar "INSERT dbo.ExtratoDemonstracao(ContaId,Referencia,Dia,Valor) VALUES(2,N'Demo-A',GETDATE(),8),(1,N'Demo-A',GETDATE(),8)")
    EsperarErro 'EXEC dbo.ConciliarExtratoDemo 2,1' 50503
    [void](Executar 'EXEC dbo.ConciliarExtratoDemo 1,1')
    EsperarErro 'EXEC dbo.ConciliarExtratoDemo 1,1' 50502
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.ExtratoDemonstracao WHERE LancamentoId IS NOT NULL') 1 'Conciliação única'
    Write-Output 'Inventário, reservas, expedição, financeiro e reaplicação da migração validados.'
} finally {
    try {
        if ($criada) {
            $conexao.ChangeDatabase('master')
            [void](Executar "DROP DATABASE [$baseTeste]")
        }
    } finally { $conexao.Dispose() }
}
