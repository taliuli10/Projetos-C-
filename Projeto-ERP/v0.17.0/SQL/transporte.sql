USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.Transportadoras',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Transportadoras(Id int IDENTITY PRIMARY KEY, Nome nvarchar(120) NOT NULL UNIQUE
        CHECK (LEN(LTRIM(RTRIM(Nome)))>0));
    CREATE TABLE dbo.Remessas(Id int IDENTITY PRIMARY KEY, PedidoId int NOT NULL UNIQUE REFERENCES dbo.Pedidos(Id),
        Quantidade decimal(12,3) NOT NULL CHECK(Quantidade>0),TransportadoraId int NOT NULL REFERENCES dbo.Transportadoras(Id), Rastreio nvarchar(80) NOT NULL
        CHECK (LEN(LTRIM(RTRIM(Rastreio)))>0), DespachoUtc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
        EntregaUtc datetime2(0) NULL, Recebedor nvarchar(120) NULL,
        UNIQUE(TransportadoraId,Rastreio),
        CHECK ((EntregaUtc IS NULL AND Recebedor IS NULL) OR
               (EntregaUtc IS NOT NULL AND Recebedor IS NOT NULL AND LEN(LTRIM(RTRIM(Recebedor)))>0)));
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.DespacharVenda @pedido int,@transportadora int,@rastreio nvarchar(80)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF NOT EXISTS(SELECT 1 FROM dbo.Pedidos WITH (UPDLOCK,HOLDLOCK) WHERE Id=@pedido AND Tipo='V' AND Situacao='concluido')
        THROW 51001,N'Selecione uma venda expedida.',1;
    IF EXISTS(SELECT 1 FROM dbo.Remessas WHERE PedidoId=@pedido)
        THROW 51002,N'Esta expedição já tem uma remessa.',1;
    DECLARE @qtd decimal(12,3);
    SELECT @qtd=p.Quantidade-COALESCE(SUM(d.Quantidade),0) FROM dbo.Pedidos p LEFT JOIN dbo.Devolucoes d ON d.PedidoId=p.Id WHERE p.Id=@pedido GROUP BY p.Quantidade;
    IF @qtd<=0 THROW 51003,N'Toda a mercadoria desta expedição já foi devolvida.',1;
    INSERT dbo.Remessas(PedidoId,TransportadoraId,Rastreio,Quantidade) VALUES(@pedido,@transportadora,LTRIM(RTRIM(@rastreio)),@qtd);
    DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @id;
END;
GO
CREATE OR ALTER PROCEDURE dbo.ConfirmarEntrega @id int,@recebedor nvarchar(120)
AS
BEGIN
    SET NOCOUNT ON;
    IF NULLIF(LTRIM(RTRIM(@recebedor)),N'') IS NULL THROW 51004,N'Informe quem recebeu a entrega.',1;
    UPDATE dbo.Remessas SET EntregaUtc=SYSUTCDATETIME(),Recebedor=LTRIM(RTRIM(@recebedor))
        WHERE Id=@id AND EntregaUtc IS NULL;
    IF @@ROWCOUNT=0 THROW 51005,N'Selecione uma remessa em trânsito.',1;
END;
GO
