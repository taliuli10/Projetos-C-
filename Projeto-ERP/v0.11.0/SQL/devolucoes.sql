USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.Devolucoes',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Devolucoes(Id int IDENTITY PRIMARY KEY,PedidoId int NOT NULL REFERENCES dbo.Pedidos(Id),
        Quantidade decimal(12,3) NOT NULL CHECK(Quantidade>0), Valor decimal(22,2) NOT NULL CHECK(Valor>0),
        Motivo nvarchar(200) NOT NULL CHECK(LEN(LTRIM(RTRIM(Motivo)))>0),Vencimento date NOT NULL,
        Solicitacao uniqueidentifier NOT NULL UNIQUE,MovimentoId int NOT NULL UNIQUE REFERENCES dbo.MovimentosEstoque(Id),
        CriadoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),BaixadoEm datetime2(0) NULL);
    CREATE INDEX IX_Devolucoes_Pedido ON dbo.Devolucoes(PedidoId);
    DECLARE @chave sysname;
    SELECT @chave=k.name FROM sys.key_constraints k
    JOIN sys.index_columns ic ON ic.object_id=k.parent_object_id AND ic.index_id=k.unique_index_id
    WHERE k.parent_object_id=OBJECT_ID('dbo.LancamentosTesouraria') AND k.type='UQ'
        AND COL_NAME(ic.object_id,ic.column_id)='PedidoId';
    IF @chave IS NOT NULL
    BEGIN
        DECLARE @removerChave nvarchar(300)=N'ALTER TABLE dbo.LancamentosTesouraria DROP CONSTRAINT '+QUOTENAME(@chave);
        EXEC sys.sp_executesql @removerChave;
    END;
    ALTER TABLE dbo.LancamentosTesouraria ALTER COLUMN PedidoId int NULL;
    ALTER TABLE dbo.LancamentosTesouraria ADD DevolucaoId int NULL REFERENCES dbo.Devolucoes(Id);
    CREATE UNIQUE INDEX UX_Lancamentos_Pedido ON dbo.LancamentosTesouraria(PedidoId) WHERE PedidoId IS NOT NULL;
END;
COMMIT;
GO
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID(N'dbo.LancamentosTesouraria') AND name='UX_Lancamentos_Devolucao')
BEGIN
    SET XACT_ABORT ON;
    BEGIN TRAN;
    CREATE UNIQUE INDEX UX_Lancamentos_Devolucao ON dbo.LancamentosTesouraria(DevolucaoId) WHERE DevolucaoId IS NOT NULL;
    ALTER TABLE dbo.LancamentosTesouraria ADD CONSTRAINT CK_Lancamentos_TituloOrigem CHECK(
        (DevolucaoId IS NULL AND PedidoId IS NOT NULL) OR (DevolucaoId IS NOT NULL AND PedidoId IS NULL));
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.DevolverPedido @pedido int,@qtd decimal(12,3),@motivo nvarchar(200),@vencimento date,@solicitacao uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    SET @motivo=LTRIM(RTRIM(@motivo));
    DECLARE @id int;
    SELECT @id=Id FROM dbo.Devolucoes WITH(UPDLOCK,HOLDLOCK) WHERE Solicitacao=@solicitacao;
    IF @id IS NOT NULL
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.Devolucoes WHERE Id=@id AND PedidoId=@pedido AND Quantidade=@qtd AND Motivo=@motivo AND Vencimento=@vencimento)
            THROW 50701,N'Esta solicitação já corresponde a outra devolução.',1;
        COMMIT;
        RETURN;
    END;
    DECLARE @tipo char(1),@produto int,@dep int,@entregue decimal(12,3),@valorTotal decimal(22,2),@devolvido decimal(12,3),@creditado decimal(22,2);
    SELECT @tipo=p.Tipo,@produto=p.ProdutoId,@dep=p.DepositoId,@entregue=p.Quantidade,@valorTotal=t.Valor
        FROM dbo.Pedidos p WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Titulos t ON t.PedidoId=p.Id WHERE p.Id=@pedido AND p.Situacao='concluido';
    IF @tipo IS NULL THROW 50702,N'Selecione um recebimento ou uma expedição concluída.',1;
    SELECT @devolvido=COALESCE(SUM(Quantidade),0),@creditado=COALESCE(SUM(Valor),0) FROM dbo.Devolucoes WHERE PedidoId=@pedido;
    IF @qtd IS NULL OR @qtd<=0 OR @qtd>@entregue-@devolvido OR NULLIF(@motivo,N'') IS NULL OR @vencimento IS NULL
        THROW 50703,N'Confira quantidade devolvível, motivo e vencimento.',1;
    DECLARE @valor decimal(22,2);
    IF @qtd=@entregue-@devolvido SET @valor=@valorTotal-@creditado;
    ELSE SET @valor=ROUND(@valorTotal*(@qtd+@devolvido)/@entregue,2)-@creditado;
    IF @valor<=0 OR (@qtd<@entregue-@devolvido AND @valor+@creditado>=@valorTotal)
        THROW 50703,N'Agrupe as quantidades para preservar o valor financeiro da devolução.',1;
    IF @tipo='C'
    BEGIN
        UPDATE dbo.Estoque SET Saldo=Saldo-@qtd WHERE ProdutoId=@produto AND DepositoId=@dep AND Saldo-Reservado>=@qtd;
        IF @@ROWCOUNT=0 THROW 50704,N'Estoque disponível insuficiente para devolver ao fornecedor.',1;
    END
    ELSE
        UPDATE dbo.Estoque SET Saldo=Saldo+@qtd WHERE ProdutoId=@produto AND DepositoId=@dep;
    INSERT dbo.MovimentosEstoque(Solicitacao,ProdutoId,OrigemId,DestinoId,Quantidade,Motivo)
        VALUES(@solicitacao,@produto,CASE WHEN @tipo='C' THEN @dep END,CASE WHEN @tipo='V' THEN @dep END,
               @qtd,LEFT(CONCAT(N'Devolução do pedido ',@pedido,N' - ',@motivo),200));
    DECLARE @movimento int=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.Devolucoes(PedidoId,Quantidade,Valor,Motivo,Vencimento,Solicitacao,MovimentoId)
        VALUES(@pedido,@qtd,@valor,@motivo,@vencimento,@solicitacao,@movimento);
    SET @id=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @id;
END;
GO
CREATE OR ALTER VIEW dbo.FinanceiroUnificado AS
    SELECT t.PedidoId AS Id,N'Pedido' AS Origem,p.Tipo AS Natureza,a.Nome AS Parceiro,t.Valor,p.Vencimento,t.BaixadoEm,l.ContaId
    FROM dbo.Titulos t JOIN dbo.Pedidos p ON p.Id=t.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
    LEFT JOIN dbo.LancamentosTesouraria l ON l.PedidoId=p.Id
    UNION ALL
    SELECT d.Id,N'Devolução',CASE WHEN p.Tipo='V' THEN 'C' ELSE 'V' END,a.Nome,d.Valor,d.Vencimento,d.BaixadoEm,l.ContaId
    FROM dbo.Devolucoes d JOIN dbo.Pedidos p ON p.Id=d.PedidoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
    LEFT JOIN dbo.LancamentosTesouraria l ON l.DevolucaoId=d.Id;
GO
CREATE OR ALTER PROCEDURE dbo.LiquidarDevolucao @id int,@conta int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    UPDATE dbo.Devolucoes SET BaixadoEm=SYSUTCDATETIME() WHERE Id=@id AND BaixadoEm IS NULL;
    IF @@ROWCOUNT=0 THROW 50705,N'Esta devolução já foi baixada ou está indisponível.',1;
    INSERT dbo.LancamentosTesouraria(ContaId,DevolucaoId,Valor)
        SELECT @conta,d.Id,CASE WHEN p.Tipo='V' THEN -d.Valor ELSE d.Valor END FROM dbo.Devolucoes d JOIN dbo.Pedidos p ON p.Id=d.PedidoId WHERE d.Id=@id;
    COMMIT;
END;
GO
