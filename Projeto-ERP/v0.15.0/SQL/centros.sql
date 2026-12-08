USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.CentrosCusto',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CentrosCusto(Id int IDENTITY PRIMARY KEY, Nome nvarchar(80) NOT NULL UNIQUE CHECK(LEN(LTRIM(RTRIM(Nome)))>0));
    CREATE TABLE dbo.ClassificacoesCusto(Id int IDENTITY PRIMARY KEY,PedidoId int NOT NULL REFERENCES dbo.Pedidos(Id),
        CentroId int NOT NULL REFERENCES dbo.CentrosCusto(Id), DataUtc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME());
    CREATE INDEX IX_Classificacoes_Pedido ON dbo.ClassificacoesCusto(PedidoId,Id DESC) INCLUDE(CentroId);
END;
COMMIT;
GO
CREATE OR ALTER VIEW dbo.FinanceiroPorCentro AS
    SELECT f.*,p.PedidoId,ce.Id AS CentroId,ce.Nome AS Centro
    FROM dbo.FinanceiroUnificado f
    LEFT JOIN dbo.Parcelas x ON f.Origem=N'Parcela' AND x.Id=f.Id
    LEFT JOIN dbo.Devolucoes d ON f.Origem=N'Devolução' AND d.Id=f.Id
    CROSS APPLY (SELECT COALESCE(x.PedidoId,d.PedidoId,f.Id) AS PedidoId) p
    OUTER APPLY(SELECT TOP(1) CentroId FROM dbo.ClassificacoesCusto WHERE PedidoId=p.PedidoId ORDER BY Id DESC) a
    LEFT JOIN dbo.CentrosCusto ce ON ce.Id=a.CentroId;
GO
