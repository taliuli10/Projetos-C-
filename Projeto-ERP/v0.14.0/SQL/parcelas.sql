USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.CondicoesPagamento',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CondicoesPagamento(Id int IDENTITY PRIMARY KEY,Nome nvarchar(80) NOT NULL UNIQUE CHECK(LEN(LTRIM(RTRIM(Nome)))>0),
        Numero int NOT NULL CHECK(Numero BETWEEN 2 AND 120),IntervaloDias int NOT NULL CHECK(IntervaloDias BETWEEN 1 AND 365));
    INSERT dbo.CondicoesPagamento VALUES(N'2 vezes a cada 30 dias',2,30);
    CREATE TABLE dbo.Parcelas(Id int IDENTITY PRIMARY KEY,PedidoId int NOT NULL REFERENCES dbo.Pedidos(Id),
        CondicaoId int NOT NULL REFERENCES dbo.CondicoesPagamento(Id),Numero int NOT NULL,Valor decimal(22,2) NOT NULL CHECK(Valor>0),
        Vencimento date NOT NULL,BaixadoEm datetime2(0) NULL,UNIQUE(PedidoId,Numero));
    ALTER TABLE dbo.LancamentosTesouraria ADD ParcelaId int NULL REFERENCES dbo.Parcelas(Id);
END;
COMMIT;
GO
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.LancamentosTesouraria') AND name='UX_Lancamentos_Parcela')
BEGIN
    BEGIN TRAN;
    ALTER TABLE dbo.LancamentosTesouraria DROP CONSTRAINT CK_Lancamentos_TituloOrigem;
    ALTER TABLE dbo.LancamentosTesouraria ADD CONSTRAINT CK_Lancamentos_TituloOrigem CHECK(
        (CASE WHEN PedidoId IS NULL THEN 0 ELSE 1 END + CASE WHEN DevolucaoId IS NULL THEN 0 ELSE 1 END +
         CASE WHEN ParcelaId IS NULL THEN 0 ELSE 1 END)=1);
    CREATE UNIQUE INDEX UX_Lancamentos_Parcela ON dbo.LancamentosTesouraria(ParcelaId) WHERE ParcelaId IS NOT NULL;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.ParcelarTitulo @pedido int,@condicao int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @total decimal(22,2),@data date,@n int,@dias int,@valor decimal(22,2),@i int=1;
    SELECT @total=t.Valor,@data=p.Vencimento FROM dbo.Titulos t WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Pedidos p ON p.Id=t.PedidoId
        WHERE t.PedidoId=@pedido AND t.BaixadoEm IS NULL;
    IF @total IS NULL OR EXISTS(SELECT 1 FROM dbo.Parcelas WHERE PedidoId=@pedido)
        THROW 50901,N'Selecione um título de pedido em aberto que ainda não foi parcelado.',1;
    SELECT @n=Numero,@dias=IntervaloDias FROM dbo.CondicoesPagamento WHERE Id=@condicao;
    IF @n IS NULL OR @total<@n*0.01 THROW 50902,N'A condição escolhida exige pelo menos um centavo por parcela.',1;
    SET @valor=ROUND(@total/@n,2,1);
    WHILE @i<=@n
    BEGIN
        INSERT dbo.Parcelas(PedidoId,CondicaoId,Numero,Valor,Vencimento)
            VALUES(@pedido,@condicao,@i,CASE WHEN @i=@n THEN @total-@valor*(@n-1) ELSE @valor END,DATEADD(day,(@i-1)*@dias,@data));
        SET @i+=1;
    END;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.LiquidarParcela @id int,@conta int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @pedido int,@titulo int;
    SELECT @pedido=PedidoId FROM dbo.Parcelas WHERE Id=@id;
    SELECT @titulo=PedidoId FROM dbo.Titulos WITH(UPDLOCK,HOLDLOCK) WHERE PedidoId=@pedido AND BaixadoEm IS NULL;
    UPDATE dbo.Parcelas SET BaixadoEm=SYSUTCDATETIME() WHERE Id=@id AND BaixadoEm IS NULL AND @titulo IS NOT NULL;
    IF @@ROWCOUNT=0 THROW 50903,N'Parcela indisponível ou já baixada.',1;
    INSERT dbo.LancamentosTesouraria(ContaId,ParcelaId,Valor)
        SELECT @conta,x.Id,CASE p.Tipo WHEN 'C' THEN -x.Valor ELSE x.Valor END FROM dbo.Parcelas x JOIN dbo.Pedidos p ON p.Id=x.PedidoId WHERE x.Id=@id;
    IF NOT EXISTS(SELECT 1 FROM dbo.Parcelas WHERE PedidoId=@pedido AND BaixadoEm IS NULL)
        UPDATE dbo.Titulos SET BaixadoEm=SYSUTCDATETIME() WHERE PedidoId=@pedido;
    COMMIT;
END;
GO

CREATE OR ALTER VIEW dbo.FinanceiroUnificado AS
    SELECT t.PedidoId AS Id,N'Pedido' AS Origem,p.Tipo AS Natureza,a.Nome AS Parceiro,t.Valor,p.Vencimento,t.BaixadoEm,l.ContaId
    FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
    LEFT JOIN dbo.LancamentosTesouraria l ON l.PedidoId=p.Id WHERE NOT EXISTS(SELECT 1 FROM dbo.Parcelas x WHERE x.PedidoId=p.Id)
    UNION ALL
    SELECT d.Id,N'Devolução',CASE WHEN p.Tipo='V' THEN 'C' ELSE 'V' END,a.Nome,d.Valor,d.Vencimento,d.BaixadoEm,l.ContaId
    FROM dbo.Devolucoes d JOIN dbo.Pedidos p ON p.Id=d.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
    LEFT JOIN dbo.LancamentosTesouraria l ON l.DevolucaoId=d.Id
    UNION ALL SELECT x.Id,N'Parcela',p.Tipo,a.Nome,x.Valor,x.Vencimento,x.BaixadoEm,l.ContaId
    FROM dbo.Parcelas x JOIN dbo.Pedidos p ON p.Id=x.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
    LEFT JOIN dbo.LancamentosTesouraria l ON l.ParcelaId=x.Id;
GO
