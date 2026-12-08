USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF COL_LENGTH(N'dbo.Estoque', N'Versao') IS NULL
    ALTER TABLE dbo.Estoque ADD Versao rowversion;

IF OBJECT_ID(N'dbo.Inventarios', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Inventarios (
        Id int IDENTITY PRIMARY KEY,
        ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),
        DepositoId int NOT NULL REFERENCES dbo.Depositos(Id),
        SaldoInicial decimal(12,3) NOT NULL,
        VersaoInicial binary(8) NOT NULL,
        Contado decimal(12,3) NULL CHECK (Contado >= 0),
        Situacao varchar(10) NOT NULL DEFAULT 'Aberto',
        MovimentoId int NULL REFERENCES dbo.MovimentosEstoque(Id),
        AbertoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
        EncerradoEm datetime2(0) NULL,
        CHECK ((Situacao='Aberto' AND EncerradoEm IS NULL AND Contado IS NULL AND MovimentoId IS NULL)
            OR (Situacao='Cancelado' AND EncerradoEm IS NOT NULL AND Contado IS NULL AND MovimentoId IS NULL)
            OR (Situacao='Conciliado' AND EncerradoEm IS NOT NULL AND Contado IS NOT NULL
                AND ((Contado=SaldoInicial AND MovimentoId IS NULL) OR (Contado<>SaldoInicial AND MovimentoId IS NOT NULL))))
    );
    CREATE UNIQUE INDEX UX_Inventarios_Aberto ON dbo.Inventarios(ProdutoId,DepositoId) WHERE Situacao='Aberto';
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.AbrirInventario @produto int, @deposito int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF EXISTS (SELECT 1 FROM dbo.Inventarios WITH (UPDLOCK,HOLDLOCK)
               WHERE ProdutoId=@produto AND DepositoId=@deposito AND Situacao='Aberto')
        THROW 50201, N'Já existe uma contagem aberta para esse produto nesse depósito.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Produtos WHERE Id=@produto)
        OR NOT EXISTS (SELECT 1 FROM dbo.Depositos WHERE Id=@deposito)
        THROW 50103, N'Produto ou depósito indisponível.', 1;
    IF NOT EXISTS (SELECT 1 FROM dbo.Estoque WITH (UPDLOCK,HOLDLOCK)
                   WHERE ProdutoId=@produto AND DepositoId=@deposito)
        INSERT dbo.Estoque(ProdutoId,DepositoId,Saldo,Reservado) VALUES (@produto,@deposito,0,0);

    INSERT dbo.Inventarios(ProdutoId,DepositoId,SaldoInicial,VersaoInicial)
        OUTPUT inserted.Id
        SELECT ProdutoId,DepositoId,Saldo,Versao FROM dbo.Estoque
        WHERE ProdutoId=@produto AND DepositoId=@deposito;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.ConciliarInventario @id int, @contado decimal(12,3)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @produto int, @deposito int, @versao binary(8), @saldo decimal(12,3), @movimento int;
    SELECT @produto=ProdutoId,@deposito=DepositoId,@versao=VersaoInicial,@saldo=SaldoInicial
        FROM dbo.Inventarios WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id AND Situacao='Aberto';
    IF @produto IS NULL
        THROW 50202, N'Selecione um inventário aberto.', 1;
    IF @contado IS NULL OR @contado<0
        THROW 50203, N'Informe uma contagem maior ou igual a zero.', 1;
    DECLARE @reservado decimal(12,3);
    SELECT @reservado=Reservado FROM dbo.Estoque WITH (UPDLOCK,HOLDLOCK)
        WHERE ProdutoId=@produto AND DepositoId=@deposito AND Versao=@versao;
    IF @reservado IS NULL
        THROW 50204, N'O estoque mudou após a abertura. Cancele este inventário e faça uma nova contagem.', 1;
    IF @contado<@reservado
        THROW 50205, N'A contagem é menor que a quantidade reservada. Confira as reservas e a contagem.', 1;

    IF @contado<>@saldo
    BEGIN
        UPDATE dbo.Estoque SET Saldo=@contado WHERE ProdutoId=@produto AND DepositoId=@deposito;
        INSERT dbo.MovimentosEstoque(Solicitacao,ProdutoId,OrigemId,DestinoId,Quantidade,Motivo)
            VALUES (NEWID(),@produto,CASE WHEN @contado<@saldo THEN @deposito END,
                    CASE WHEN @contado>@saldo THEN @deposito END,ABS(@contado-@saldo),CONCAT(N'Inventário nº ',@id));
        SET @movimento=CONVERT(int,SCOPE_IDENTITY());
    END;
    UPDATE dbo.Inventarios SET Contado=@contado, Situacao='Conciliado', MovimentoId=@movimento,
        EncerradoEm=SYSUTCDATETIME() WHERE Id=@id;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.CancelarInventario @id int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Inventarios SET Situacao='Cancelado', EncerradoEm=SYSUTCDATETIME()
        WHERE Id=@id AND Situacao='Aberto';
    IF @@ROWCOUNT=0 THROW 50202, N'Selecione um inventário aberto.', 1;
END;
GO
