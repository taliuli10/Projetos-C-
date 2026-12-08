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
    foreach ($vez in 1,2) {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql 'ordens.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    [void](Executar "INSERT dbo.Produtos(Codigo,Nome,Preco) VALUES('B','Produto B',10);")
    $produtoB = Executar "SELECT Id FROM dbo.Produtos WHERE Codigo='B'"
    $compra = Executar "DECLARE @it dbo.ItensOrdem; INSERT @it VALUES(1,6,10,10),($produtoB,2,5,0); EXEC dbo.CriarOrdem 'C',1,1,'20300101',@it"
    $itemA = Executar "SELECT Id FROM dbo.OrdemItens WHERE OrdemId=$compra AND ProdutoId=1"
    $itemB = Executar "SELECT Id FROM dbo.OrdemItens WHERE OrdemId=$compra AND ProdutoId=$produtoB"
    EsperarErro "EXEC dbo.SalvarProduto $produtoB,'B','Produto B',10,'Geral','KG'" 50301
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $itemA,2,@k; EXEC dbo.AtenderItemOrdem $itemA,2,@k")
    Conferir (Executar "SELECT Atendido FROM dbo.OrdemItens WHERE Id=$itemA") 2 'Reentrega idempotente'
    EsperarErro "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $itemA,5,@k" 50605
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $itemA,4,@k; SET @k=NEWID(); EXEC dbo.AtenderItemOrdem $itemB,2,@k")
    Conferir (Executar "SELECT Situacao FROM dbo.Ordens WHERE Id=$compra") 'concluida' 'Compra atendida'
    Conferir (Executar "SELECT SUM(t.Valor) FROM dbo.Titulos t JOIN dbo.EntregasOrdem e ON e.PedidoId=t.PedidoId JOIN dbo.OrdemItens i ON i.Id=e.ItemId WHERE i.OrdemId=$compra") 64 'Compra líquida de desconto'
    $venda = Executar "DECLARE @it dbo.ItensOrdem; INSERT @it VALUES(1,3,10,0),($produtoB,3,5,0); EXEC dbo.CriarOrdem 'V',1,1,'20300101',@it"
    EsperarErro "EXEC dbo.AlterarOrdem $venda,'reservar'" 50603
    Conferir (Executar 'SELECT SUM(Reservado) FROM dbo.Estoque') 0 'Reserva atômica dos itens'
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.MovimentarEstoque @k,$produtoB,NULL,1,1,N'Teste'; EXEC dbo.AlterarOrdem $venda,'reservar'")
    $vendido = Executar "SELECT Id FROM dbo.OrdemItens WHERE OrdemId=$venda AND ProdutoId=1"
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $vendido,1,@k; EXEC dbo.AlterarOrdem $venda,'cancelar'")
    Conferir (Executar 'SELECT SUM(Reservado) FROM dbo.Estoque') 0 'Cancelamento do saldo reservado'
    Conferir (Executar "SELECT Atendido FROM dbo.OrdemItens WHERE Id=$vendido") 1 'Expedição preservada'
    foreach ($vez in 1,2) {
        $script = (Get-Content -LiteralPath (Join-Path $pastaSql 'devolucoes.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) {
            if ($lote.Trim()) { [void](Executar $lote) }
        }
    }
    $devolucao = Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.DevolverPedido 1,1,N'Troca','20300101',@k"
    Conferir (Executar "SELECT Valor FROM dbo.FinanceiroUnificado WHERE Origem=N'Devolução' AND Id=$devolucao AND Natureza='C'") 2 'Estorno de venda'
    EsperarErro "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.DevolverPedido 1,4,N'Troca','20300101',@k" 50703
    [void](Executar "EXEC dbo.LiquidarDevolucao $devolucao,2")
    EsperarErro "EXEC dbo.LiquidarDevolucao $devolucao,2" 50705
    Conferir (Executar "SELECT Valor FROM dbo.LancamentosTesouraria WHERE DevolucaoId=$devolucao") -2 'Saída de caixa da devolução de venda'
    $chave=[guid]::NewGuid().ToString()
    $devolucaoCompra=Executar "EXEC dbo.DevolverPedido 2,2,N'Teste','20300101','$chave'"
    [void](Executar "EXEC dbo.DevolverPedido 2,2,N'Teste','20300101','$chave'")
    EsperarErro "EXEC dbo.DevolverPedido 2,1,N'Teste','20300101','$chave'" 50701
    Conferir (Executar "SELECT Valor FROM dbo.FinanceiroUnificado WHERE Origem=N'Devolução' AND Id=$devolucaoCompra AND Natureza='V'") 10 'Estorno de compra'
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Devolucoes WHERE PedidoId=2") 1 'Devolução idempotente'
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'cotacoes.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($vez in 1,2) {
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    }
    [void](Executar "INSERT dbo.Cotacoes(ProdutoId,DepositoId,Quantidade,Unidade,Vencimento) VALUES(1,1,2,'KG','20300101')")
    $proposta=Executar 'EXEC dbo.RegistrarProposta 1,1,5050'
    $ordemCotada=Executar "EXEC dbo.ConverterProposta $proposta"
    EsperarErro "EXEC dbo.ConverterProposta $proposta" 50804
    $itemCotado=Executar "SELECT Id FROM dbo.OrdemItens WHERE OrdemId=$ordemCotada"
    EsperarErro "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $itemCotado,1,@k" 50801
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'filiais.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($vez in 1,2) {
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    }
    Conferir (Executar "SELECT COUNT(*) FROM dbo.LocaisOperacionais WHERE Filial='Matriz' AND Municipio=N'Vitória'") 2 'Migração dos depósitos'
    [void](Executar "INSERT dbo.Empresas(Nome) VALUES('Empresa B'); INSERT dbo.Filiais(EmpresaId,Nome,Municipio,UF) VALUES(2,'Matriz','Serra','ES'); INSERT dbo.Depositos(Nome,FilialId) VALUES('Galpão B',2)")
    Conferir (Executar "SELECT Empresa FROM dbo.LocaisOperacionais WHERE Deposito=N'Galpão B'") 'Empresa B' 'Depósito de outra empresa'
    EsperarErro "INSERT dbo.Depositos(Nome,FilialId) VALUES('Inválido',9999)" 547
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'parcelas.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($vez in 1,2) {
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    }
    $pedidoParcelado=Executar 'SELECT MIN(PedidoId) FROM dbo.Titulos WHERE BaixadoEm IS NULL'
    [void](Executar "EXEC dbo.ParcelarTitulo $pedidoParcelado,1")
    EsperarErro "EXEC dbo.LiquidarTitulo $pedidoParcelado,1" 50901
    EsperarErro "EXEC dbo.ParcelarTitulo $pedidoParcelado,1" 50901
    Conferir (Executar "SELECT SUM(Valor) FROM dbo.Parcelas WHERE PedidoId=$pedidoParcelado") (Executar "SELECT Valor FROM dbo.Titulos WHERE PedidoId=$pedidoParcelado") 'Total das parcelas'
    [void](Executar 'EXEC dbo.LiquidarParcela 1,1')
    EsperarErro 'EXEC dbo.LiquidarParcela 1,1' 50903
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Titulos WHERE PedidoId=$pedidoParcelado AND BaixadoEm IS NULL") 1 'Baixa parcial'
    [void](Executar 'EXEC dbo.LiquidarParcela 2,1')
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Titulos WHERE PedidoId=$pedidoParcelado AND BaixadoEm IS NOT NULL") 1 'Quitação integral'
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'centros.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($vez in 1,2) {
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    }
    [void](Executar "INSERT dbo.CentrosCusto VALUES('Comercial'),('Operacional'); INSERT dbo.ClassificacoesCusto(PedidoId,CentroId) VALUES($pedidoParcelado,1),($pedidoParcelado,2)")
    Conferir (Executar "SELECT COUNT(*) FROM dbo.FinanceiroPorCentro WHERE PedidoId=$pedidoParcelado AND Origem='Parcela' AND Centro='Operacional'") 2 'Parcelas herdam classificação atual'
    Conferir (Executar 'SELECT COUNT(*) FROM dbo.FinanceiroPorCentro') (Executar 'SELECT COUNT(*) FROM dbo.FinanceiroUnificado') 'Reclassificação não duplica valores'
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'margem.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    $itemMargem=Executar "INSERT dbo.Produtos(Codigo,Nome,Preco) OUTPUT inserted.Id VALUES('MARGEM','Amostra',10)"
    $compraMargem=Executar "INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento) OUTPUT inserted.Id VALUES('C','aberto',1,$itemMargem,1,2,4,GETDATE())"
    [void](Executar "EXEC dbo.ProcessarPedido $compraMargem,'concluir'")
    $vendaMargem=Executar "INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento) OUTPUT inserted.Id VALUES('V','aberto',1,$itemMargem,1,2,10,GETDATE())"
    [void](Executar "EXEC dbo.ProcessarPedido $vendaMargem,'reservar'; EXEC dbo.ProcessarPedido $vendaMargem,'concluir'")
    Conferir (Executar "SELECT [Margem estimada] FROM dbo.MargemPorProduto('20000101','20991231') WHERE Código='MARGEM'") 12 'Margem de venda'
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.DevolverPedido $vendaMargem,1,N'Conferir margem','20300101',@k")
    Conferir (Executar "SELECT [Margem estimada] FROM dbo.MargemPorProduto('20000101','20991231') WHERE Código='MARGEM'") 6 'Margem líquida de devolução'
    $script=(Get-Content -LiteralPath (Join-Path $pastaSql 'transporte.sql') -Raw -Encoding UTF8).Replace('SistemaLogin',$baseTeste)
    foreach ($vez in 1,2) {
        foreach ($lote in ($script -split '(?im)^\s*GO[ \t]*\r?$')) { if ($lote.Trim()) { [void](Executar $lote) } }
    }
    [void](Executar "INSERT dbo.Transportadoras(Nome) VALUES('Transportes de demonstração')")
    EsperarErro "EXEC dbo.DespacharVenda $compraMargem,1,'R1'" 51001
    $remessa=Executar "EXEC dbo.DespacharVenda $vendaMargem,1,'R1'"
    Conferir (Executar "SELECT Quantidade FROM dbo.Remessas WHERE Id=$remessa") 1 'Despacho líquido de devolução'
    EsperarErro "EXEC dbo.DespacharVenda $vendaMargem,1,'R2'" 51002
    EsperarErro "EXEC dbo.ConfirmarEntrega $remessa,' '" 51004
    [void](Executar "EXEC dbo.ConfirmarEntrega $remessa,'Recebedor fictício'")
    EsperarErro "EXEC dbo.ConfirmarEntrega $remessa,'Outro'" 51005
    Conferir (Executar "SELECT COUNT(*) FROM dbo.Remessas WHERE Id=$remessa AND EntregaUtc IS NOT NULL AND Recebedor=N'Recebedor fictício'") 1 'Entrega confirmada'
    $aplicativo = (Resolve-Path (Join-Path $PSScriptRoot '../Loader Completo/bin/Release/Loader Completo.exe')).Path
    $pastaTela = Join-Path ([IO.Path]::GetTempPath()) $baseTeste
    [void][IO.Directory]::CreateDirectory($pastaTela)
    $testeTela = Join-Path $pastaTela 'Telas.exe'
    $configTela = "$testeTela.config"
    try {
        $compilador = Join-Path $env:WINDIR 'Microsoft.NET/Framework/v4.0.30319/csc.exe'
        & $compilador /nologo /target:exe /platform:x86 "/out:$testeTela" /r:System.Configuration.dll /r:System.Windows.Forms.dll (Join-Path $PSScriptRoot 'Telas.cs')
        if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de telas.' }
        $config = '<configuration><connectionStrings><add name="ERP" connectionString="Server=(localdb)\MSSQLLocalDB;Initial Catalog='+$baseTeste+';Integrated Security=True" /></connectionStrings></configuration>'
        [IO.File]::WriteAllText($configTela,$config)
        & $testeTela $aplicativo
        if ($LASTEXITCODE) { throw 'Falha no teste das telas do ERP.' }
    } finally {
        foreach ($arquivo in $testeTela,$configTela) {
            if ([IO.File]::Exists($arquivo)) { [IO.File]::Delete($arquivo) }
        }
        [IO.Directory]::Delete($pastaTela)
    }
    $admin=Executar "SELECT id FROM dbo.Usuarios WHERE nivelAcesso='administrador'"
    $leitorId=Executar "SELECT id FROM dbo.Usuarios WHERE nivelAcesso='usuario'"
    EsperarErro "EXEC dbo.AprovarDocumento 'O',$ordemCotada,$leitorId" 50802
    [void](Executar "EXEC dbo.AprovarDocumento 'O',$ordemCotada,$admin")
    [void](Executar "DECLARE @k uniqueidentifier=NEWID(); EXEC dbo.AtenderItemOrdem $itemCotado,2,@k")
    Conferir (Executar "SELECT Situacao FROM dbo.Ordens WHERE Id=$ordemCotada") 'concluida' 'Compra cotada e aprovada'
    # Duas sessões disputam a baixa do mesmo título. A primeira mantém a transação aberta.
    $pedidoConcorrente=Executar "SELECT MIN(t.PedidoId) FROM dbo.Titulos t WHERE t.BaixadoEm IS NULL AND NOT EXISTS(SELECT 1 FROM dbo.Parcelas x WHERE x.PedidoId=t.PedidoId)"
    if (!$pedidoConcorrente) { throw 'O teste concorrente requer um título em aberto.' }
    $segunda=[Data.SqlClient.SqlConnection]::new("Server=(localdb)\MSSQLLocalDB;Database=$baseTeste;Integrated Security=True;Pooling=False;Asynchronous Processing=True")
    try {
        $segunda.Open()
        [void](Executar "BEGIN TRAN; EXEC dbo.LiquidarTitulo $pedidoConcorrente,1")
        $comandoConcorrente=$segunda.CreateCommand()
        try {
            $comandoConcorrente.CommandText="EXEC dbo.LiquidarTitulo @pedido,1"
            $comandoConcorrente.Parameters.Add('@pedido',[Data.SqlDbType]::Int).Value=$pedidoConcorrente
            $pendente=$comandoConcorrente.BeginExecuteNonQuery()
            if ($pendente.AsyncWaitHandle.WaitOne(250)) { throw 'A segunda sessão encerrou antes da liberação da primeira.' }
            [void](Executar 'COMMIT')
            try {
                [void]$comandoConcorrente.EndExecuteNonQuery($pendente)
                throw 'As duas sessões conseguiram baixar o mesmo título.'
            } catch [Data.SqlClient.SqlException] {
                if ($_.Exception.Number -ne 50004) { throw }
            }
        } finally {
            [void](Executar 'IF @@TRANCOUNT>0 ROLLBACK')
            $comandoConcorrente.Dispose()
        }
    } finally { $segunda.Dispose() }
    Conferir (Executar "SELECT COUNT(*) FROM dbo.LancamentosTesouraria WHERE PedidoId=$pedidoConcorrente") 1 'Baixa concorrente sem duplicação'
    $backup=$null
    $restaurado=$null
    try {
        $ferramenta=Join-Path $pastaSql 'Backup-ERP.ps1'
        $backup=& $ferramenta -Banco $baseTeste -Pasta ([IO.Path]::GetTempPath())
        $restaurado=& $ferramenta -RestaurarArquivo $backup
        if ($restaurado -notmatch '^ERP_Restaurado_[0-9a-f]{32}$') { throw 'Nome de restauração inesperado.' }
        $conexao.ChangeDatabase($restaurado)
        Conferir (Executar 'SELECT COUNT(*) FROM dbo.Devolucoes') 3 'Devoluções restauradas'
        Conferir (Executar 'SELECT COUNT(*) FROM dbo.Usuarios') 3 'Permissões restauradas'
    } finally {
        $conexao.ChangeDatabase($baseTeste)
        if ($restaurado -match '^ERP_Restaurado_[0-9a-f]{32}$') { [void](Executar "DROP DATABASE [$restaurado]") }
        if ($backup -and [IO.Path]::GetFileName($backup).StartsWith($baseTeste+'_')) { [IO.File]::Delete($backup) }
    }
    Write-Output 'Fluxos do ERP, perfis, backup e restauração em outra base validados.'
} finally {
    try {
        if ($criada) {
            $conexao.ChangeDatabase('master')
            [void](Executar "DROP DATABASE [$baseTeste]")
        }
    } finally { $conexao.Dispose() }
}
