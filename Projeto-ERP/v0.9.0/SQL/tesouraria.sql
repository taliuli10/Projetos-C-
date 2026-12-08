USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.ContasTesouraria',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ContasTesouraria (
        Id int IDENTITY PRIMARY KEY, Nome nvarchar(80) NOT NULL UNIQUE CHECK(LEN(LTRIM(RTRIM(Nome)))>0));
    INSERT dbo.ContasTesouraria(Nome) VALUES (N'Caixa'),(N'Banco fictício de Vitória');
    CREATE TABLE dbo.LancamentosTesouraria (
        Id int IDENTITY PRIMARY KEY, ContaId int NOT NULL REFERENCES dbo.ContasTesouraria(Id),
        PedidoId int NOT NULL UNIQUE REFERENCES dbo.Pedidos(Id), Valor decimal(22,2) NOT NULL CHECK(Valor<>0),
        Dia date NOT NULL DEFAULT CONVERT(date,GETDATE()), CriadoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME());
    CREATE TABLE dbo.ExtratoDemonstracao (
        Id int IDENTITY PRIMARY KEY, ContaId int NOT NULL REFERENCES dbo.ContasTesouraria(Id),
        Referencia nvarchar(80) NOT NULL CHECK(LEN(LTRIM(RTRIM(Referencia)))>0),
        Dia date NOT NULL, Valor decimal(22,2) NOT NULL CHECK(Valor<>0),
        LancamentoId int NULL REFERENCES dbo.LancamentosTesouraria(Id),
        UNIQUE(ContaId,Referencia));
    CREATE UNIQUE INDEX UX_Extrato_Lancamento ON dbo.ExtratoDemonstracao(LancamentoId) WHERE LancamentoId IS NOT NULL;
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.LiquidarTitulo @pedido int,@conta int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF NOT EXISTS (SELECT 1 FROM dbo.ContasTesouraria WHERE Id=@conta)
        THROW 50501,N'Selecione uma conta de caixa ou banco.',1;
    EXEC dbo.ProcessarPedido @pedido,'baixar';
    INSERT dbo.LancamentosTesouraria(ContaId,PedidoId,Valor)
        SELECT @conta,t.PedidoId,CASE WHEN p.Tipo='C' THEN -t.Valor ELSE t.Valor END
        FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId WHERE t.PedidoId=@pedido;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.ConciliarExtratoDemo @extrato int,@lancamento int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @conta int,@dia date,@valor decimal(22,2);
    SELECT @conta=ContaId,@dia=Dia,@valor=Valor FROM dbo.LancamentosTesouraria WITH(UPDLOCK,HOLDLOCK) WHERE Id=@lancamento;
    IF EXISTS(SELECT 1 FROM dbo.ExtratoDemonstracao WHERE LancamentoId=@lancamento)
        THROW 50502,N'Este lançamento já foi conciliado.',1;
    UPDATE dbo.ExtratoDemonstracao SET LancamentoId=@lancamento
        WHERE Id=@extrato AND LancamentoId IS NULL AND ContaId=@conta AND Dia=@dia AND Valor=@valor;
    IF @@ROWCOUNT=0 THROW 50503,N'Confira se conta, data, sentido e valor coincidem e se a linha está pendente.',1;
    COMMIT;
END;
GO
