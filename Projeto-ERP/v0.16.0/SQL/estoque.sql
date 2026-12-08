USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;

IF COL_LENGTH(N'dbo.Estoque', N'Minimo') IS NULL
    ALTER TABLE dbo.Estoque ADD Minimo decimal(12,3) NOT NULL
        CONSTRAINT DF_Estoque_Minimo DEFAULT 0
        CONSTRAINT CK_Estoque_Minimo CHECK (Minimo >= 0);

IF OBJECT_ID(N'dbo.MovimentosEstoque', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MovimentosEstoque (
        Id int IDENTITY CONSTRAINT PK_MovimentosEstoque PRIMARY KEY,
        Solicitacao uniqueidentifier NOT NULL CONSTRAINT UQ_MovimentosEstoque_Solicitacao UNIQUE,
        ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),
        OrigemId int NULL REFERENCES dbo.Depositos(Id),
        DestinoId int NULL REFERENCES dbo.Depositos(Id),
        Quantidade decimal(12,3) NOT NULL CHECK (Quantidade > 0),
        Motivo nvarchar(200) NOT NULL CHECK (LEN(LTRIM(RTRIM(Motivo))) > 0),
        DataUtc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_MovimentosEstoque_Depositos CHECK (
            (OrigemId IS NULL AND DestinoId IS NOT NULL)
            OR (OrigemId IS NOT NULL AND DestinoId IS NULL)
            OR (OrigemId IS NOT NULL AND DestinoId IS NOT NULL AND OrigemId <> DestinoId)
        )
    );
END;

COMMIT;
GO

CREATE OR ALTER PROCEDURE dbo.MovimentarEstoque
    @solicitacao uniqueidentifier,
    @produto int,
    @origem int,
    @destino int,
    @quantidade decimal(12,3),
    @motivo nvarchar(200)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;

    SET @motivo=LTRIM(RTRIM(@motivo));
    IF @solicitacao IS NULL OR @produto IS NULL OR ISNULL(@quantidade,0)<=0
       OR NULLIF(@motivo,N'') IS NULL
       OR (@origem IS NULL AND @destino IS NULL) OR @origem=@destino
        THROW 50101, N'Informe produto, quantidade positiva, motivo e depósitos válidos.', 1;

    DECLARE @anterior int;
    SELECT @anterior=Id FROM dbo.MovimentosEstoque WITH (UPDLOCK,HOLDLOCK)
    WHERE Solicitacao=@solicitacao;
    IF @anterior IS NOT NULL
    BEGIN
        IF NOT EXISTS (
            SELECT ProdutoId, OrigemId, DestinoId, Quantidade, Motivo FROM dbo.MovimentosEstoque WHERE Id=@anterior
            INTERSECT
            SELECT @produto, @origem, @destino, @quantidade, @motivo
        )
            THROW 50102, N'A solicitação já foi registrada com dados diferentes.', 1;
        COMMIT;
        RETURN;
    END;

    IF NOT EXISTS (SELECT 1 FROM dbo.Produtos WHERE Id=@produto)
       OR (@origem IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Depositos WHERE Id=@origem))
       OR (@destino IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Depositos WHERE Id=@destino))
        THROW 50103, N'Produto ou depósito indisponível.', 1;

    -- Adquire os bloqueios dos dois saldos na mesma ordem nas transferências.
    DECLARE @primeiro int=COALESCE(@origem,@destino), @segundo int, @saldo decimal(12,3);
    IF @origem IS NOT NULL AND @destino IS NOT NULL
    BEGIN
        SET @primeiro=CASE WHEN @origem<@destino THEN @origem ELSE @destino END;
        SET @segundo=CASE WHEN @origem<@destino THEN @destino ELSE @origem END;
    END;
    SELECT @saldo=Saldo FROM dbo.Estoque WITH (UPDLOCK,HOLDLOCK)
        WHERE DepositoId=@primeiro AND ProdutoId=@produto;
    IF @segundo IS NOT NULL
        SELECT @saldo=Saldo FROM dbo.Estoque WITH (UPDLOCK,HOLDLOCK)
            WHERE DepositoId=@segundo AND ProdutoId=@produto;

    IF @origem IS NOT NULL
    BEGIN
        UPDATE dbo.Estoque SET Saldo=Saldo-@quantidade
            WHERE DepositoId=@origem AND ProdutoId=@produto AND Saldo-Reservado>=@quantidade;
        IF @@ROWCOUNT=0
            THROW 50104, N'Saldo disponível insuficiente. O estoque reservado fica protegido.', 1;
    END;

    IF @destino IS NOT NULL
    BEGIN
        UPDATE dbo.Estoque SET Saldo=Saldo+@quantidade
            WHERE DepositoId=@destino AND ProdutoId=@produto;
        IF @@ROWCOUNT=0
            INSERT dbo.Estoque(ProdutoId,DepositoId,Saldo,Reservado) VALUES(@produto,@destino,@quantidade,0);
    END;

    INSERT dbo.MovimentosEstoque(Solicitacao,ProdutoId,OrigemId,DestinoId,Quantidade,Motivo)
        OUTPUT inserted.Id
        VALUES(@solicitacao,@produto,@origem,@destino,@quantidade,@motivo);
    COMMIT;
END;
GO

CREATE OR ALTER PROCEDURE dbo.DefinirMinimoEstoque
    @produto int, @deposito int, @minimo decimal(12,3)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF @minimo IS NULL OR @minimo<0
        THROW 50105, N'O estoque mínimo deve ser maior ou igual a zero.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Produtos WHERE Id=@produto)
       OR NOT EXISTS (SELECT 1 FROM dbo.Depositos WHERE Id=@deposito)
        THROW 50103, N'Produto ou depósito indisponível.', 1;
    UPDATE dbo.Estoque WITH (UPDLOCK,SERIALIZABLE) SET Minimo=@minimo
        WHERE ProdutoId=@produto AND DepositoId=@deposito;
    IF @@ROWCOUNT=0
        INSERT dbo.Estoque(ProdutoId,DepositoId,Saldo,Reservado,Minimo) VALUES(@produto,@deposito,0,0,@minimo);
    COMMIT;
END;
GO
