USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;

IF OBJECT_ID(N'dbo.Parceiros', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Parceiros (
        Id int IDENTITY PRIMARY KEY,
        Nome nvarchar(120) NOT NULL,
        Cliente bit NOT NULL,
        Fornecedor bit NOT NULL,
        CONSTRAINT CK_Parceiros_Tipo CHECK (Cliente = 1 OR Fornecedor = 1)
    );
END;

IF OBJECT_ID(N'dbo.Depositos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Depositos (Id int IDENTITY PRIMARY KEY, Nome nvarchar(80) NOT NULL UNIQUE);
    INSERT dbo.Depositos(Nome) VALUES(N'Principal');
END;

IF OBJECT_ID(N'dbo.Estoque', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Estoque (
        ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),
        DepositoId int NOT NULL REFERENCES dbo.Depositos(Id),
        Saldo decimal(12,3) NOT NULL,
        Reservado decimal(12,3) NOT NULL,
        PRIMARY KEY (DepositoId, ProdutoId),
        CONSTRAINT CK_Estoque_Saldo CHECK (Saldo >= Reservado AND Reservado >= 0)
    );
END;

IF OBJECT_ID(N'dbo.Pedidos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Pedidos (
        Id int IDENTITY PRIMARY KEY,
        Tipo char(1) NOT NULL CHECK (Tipo IN ('C', 'V')),
        Situacao varchar(12) NOT NULL CHECK (Situacao IN ('aberto','reservado','concluido','cancelado')),
        ParceiroId int NOT NULL REFERENCES dbo.Parceiros(Id),
        ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),
        DepositoId int NOT NULL REFERENCES dbo.Depositos(Id),
        Quantidade decimal(12,3) NOT NULL CHECK (Quantidade > 0),
        Preco decimal(12,2) NOT NULL CHECK (Preco > 0),
        CONSTRAINT CK_Pedidos_Total CHECK (ROUND(Quantidade*Preco,2) > 0),
        Vencimento date NOT NULL,
        CriadoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.Movimentos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Movimentos (
        Id int IDENTITY PRIMARY KEY,
        PedidoId int NOT NULL UNIQUE REFERENCES dbo.Pedidos(Id),
        Quantidade decimal(12,3) NOT NULL CHECK (Quantidade <> 0),
        DataUtc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME()
    );
END;

IF OBJECT_ID(N'dbo.Titulos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Titulos (
        Id int IDENTITY PRIMARY KEY,
        PedidoId int NOT NULL UNIQUE REFERENCES dbo.Pedidos(Id),
        Valor decimal(22,2) NOT NULL CHECK (Valor > 0),
        BaixadoEm datetime2(0) NULL
    );
END;
COMMIT;
GO

CREATE OR ALTER PROCEDURE dbo.ProcessarPedido
    @id int,
    @acao varchar(12)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;

    DECLARE @tipo char(1), @situacao varchar(12), @produto int, @deposito int,
            @quantidade decimal(12,3), @preco decimal(12,2);
    SELECT @tipo=Tipo, @situacao=Situacao, @produto=ProdutoId, @deposito=DepositoId,
           @quantidade=Quantidade, @preco=Preco
      FROM dbo.Pedidos WITH (UPDLOCK, HOLDLOCK) WHERE Id=@id;
    IF @tipo IS NULL
        THROW 50001, 'Selecione um pedido válido.', 1;

    IF @acao='baixar' AND OBJECT_ID('dbo.Parcelas') IS NOT NULL
    BEGIN
        DECLARE @tituloBloqueado int;
        SELECT @tituloBloqueado=PedidoId FROM dbo.Titulos WITH(UPDLOCK,HOLDLOCK) WHERE PedidoId=@id;
        IF EXISTS(SELECT 1 FROM dbo.Parcelas WHERE PedidoId=@id) THROW 50901,N'Baixe as parcelas individualmente.',1;
    END;
    IF @acao IN ('reservar','concluir') AND OBJECT_ID('dbo.VerificarAlcada') IS NOT NULL EXEC dbo.VerificarAlcada 'P',@id;
    IF @acao='reservar' AND @tipo='V' AND @situacao='aberto'
    BEGIN
        UPDATE dbo.Estoque SET Reservado += @quantidade
          WHERE ProdutoId=@produto AND DepositoId=@deposito AND Saldo-Reservado>=@quantidade;
        IF @@ROWCOUNT=0
            THROW 50002, 'Estoque disponível insuficiente para a reserva.', 1;
        UPDATE dbo.Pedidos SET Situacao='reservado' WHERE Id=@id;
    END
    ELSE IF @acao='concluir' AND ((@tipo='C' AND @situacao='aberto') OR (@tipo='V' AND @situacao='reservado'))
    BEGIN
        IF @tipo='C'
        BEGIN
            UPDATE dbo.Estoque WITH (UPDLOCK, SERIALIZABLE) SET Saldo += @quantidade
              WHERE ProdutoId=@produto AND DepositoId=@deposito;
            IF @@ROWCOUNT=0
                INSERT dbo.Estoque(ProdutoId,DepositoId,Saldo,Reservado) VALUES(@produto,@deposito,@quantidade,0);
        END
        ELSE
        BEGIN
            UPDATE dbo.Estoque SET Saldo -= @quantidade, Reservado -= @quantidade
              WHERE ProdutoId=@produto AND DepositoId=@deposito AND Reservado>=@quantidade;
            IF @@ROWCOUNT=0
                THROW 50003, 'Reserva indisponível para expedição.', 1;
        END;
        INSERT dbo.Movimentos(PedidoId,Quantidade) VALUES(@id,CASE WHEN @tipo='C' THEN @quantidade ELSE -@quantidade END);
        INSERT dbo.Titulos(PedidoId,Valor) VALUES(@id,ROUND(@quantidade*@preco,2));
        UPDATE dbo.Pedidos SET Situacao='concluido' WHERE Id=@id;
    END
    ELSE IF @acao='cancelar' AND @situacao IN ('aberto','reservado')
    BEGIN
        IF @situacao='reservado'
        BEGIN
            UPDATE dbo.Estoque SET Reservado -= @quantidade
              WHERE ProdutoId=@produto AND DepositoId=@deposito AND Reservado>=@quantidade;
            IF @@ROWCOUNT=0
                THROW 50003, 'Reserva indisponível para cancelamento.', 1;
        END;
        UPDATE dbo.Pedidos SET Situacao='cancelado' WHERE Id=@id;
    END
    ELSE IF @acao='baixar' AND @situacao='concluido'
    BEGIN
        UPDATE dbo.Titulos SET BaixadoEm=SYSUTCDATETIME() WHERE PedidoId=@id AND BaixadoEm IS NULL;
        IF @@ROWCOUNT=0
            THROW 50004, 'O título já está baixado ou indisponível.', 1;
    END
    ELSE
        THROW 50005, 'A ação não se aplica à situação atual do pedido.', 1;

    COMMIT;
END;
GO
