USE SistemaLogin;
GO
CREATE OR ALTER FUNCTION dbo.MargemPorProduto(@inicio date,@fim date)
RETURNS TABLE AS RETURN
(
    WITH eventos AS (
        SELECT m.Id AS Expedicao,p.ProdutoId,p.DepositoId,p.Quantidade,t.Valor AS Receita
        FROM dbo.Pedidos p JOIN dbo.Movimentos m ON m.PedidoId=p.Id JOIN dbo.Titulos t ON t.PedidoId=p.Id
        WHERE p.Tipo='V' AND m.DataUtc>=@inicio AND m.DataUtc<DATEADD(day,1,@fim)
        UNION ALL
        SELECT m.Id,p.ProdutoId,p.DepositoId,-d.Quantidade,-d.Valor
        FROM dbo.Devolucoes d JOIN dbo.Pedidos p ON p.Id=d.PedidoId JOIN dbo.Movimentos m ON m.PedidoId=p.Id
        WHERE p.Tipo='V' AND d.CriadoEm>=@inicio AND d.CriadoEm<DATEADD(day,1,@fim)
    ), totais AS (
        SELECT e.ProdutoId,SUM(e.Quantidade) AS Quantidade,SUM(e.Receita) AS Receita,
            CASE WHEN COUNT_BIG(*)=COUNT_BIG(c.Preco) THEN SUM(e.Quantidade*c.Preco) END AS Custo
        FROM eventos e OUTER APPLY (
            SELECT TOP(1) p.Preco FROM dbo.Movimentos m JOIN dbo.Pedidos p ON p.Id=m.PedidoId
            WHERE p.Tipo='C' AND p.ProdutoId=e.ProdutoId AND p.DepositoId=e.DepositoId AND m.Id<e.Expedicao
            ORDER BY m.Id DESC
        ) c GROUP BY e.ProdutoId
    )
    SELECT p.Codigo AS Código,p.Nome AS Produto,p.Unidade,t.Quantidade,t.Receita,
        ROUND(t.Custo,2) AS [Custo estimado],ROUND(t.Receita-t.Custo,2) AS [Margem estimada],
        CAST(100.0*((t.Receita-t.Custo)/NULLIF(t.Receita,0)) AS decimal(28,2)) AS [Margem (%)],
        CASE WHEN t.Custo IS NULL THEN N'Falta compra anterior' ELSE N'Última compra no depósito' END AS Referência
    FROM totais t JOIN dbo.Produtos p ON p.Id=t.ProdutoId
);
GO
