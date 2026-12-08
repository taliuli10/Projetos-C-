USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.DocumentosDemonstracao',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DocumentosDemonstracao (
        Id int IDENTITY PRIMARY KEY,
        PedidoId int NOT NULL UNIQUE REFERENCES dbo.Pedidos(Id),
        Emitente nvarchar(120) NOT NULL,
        Municipio nvarchar(80) NOT NULL,
        UF char(2) NOT NULL,
        Destinatario nvarchar(120) NOT NULL,
        Produto nvarchar(120) NOT NULL,
        Unidade nvarchar(10) NOT NULL,
        Quantidade decimal(12,3) NOT NULL,
        Valor decimal(22,2) NOT NULL,
        EmitidoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(),
        CanceladoEm datetime2(0) NULL,
        Motivo nvarchar(200) NULL,
        CHECK ((CanceladoEm IS NULL AND Motivo IS NULL) OR (CanceladoEm IS NOT NULL AND LEN(LTRIM(RTRIM(Motivo)))>0 AND Motivo IS NOT NULL))
    );
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.EmitirDocumentoDemo @pedido int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF EXISTS (SELECT 1 FROM dbo.DocumentosDemonstracao WITH (UPDLOCK,HOLDLOCK) WHERE PedidoId=@pedido)
        THROW 50401,N'Este pedido já possui um documento de demonstração. Consulte a aba Fiscal (simulação).',1;
    INSERT dbo.DocumentosDemonstracao(PedidoId,Emitente,Municipio,UF,Destinatario,Produto,Unidade,Quantidade,Valor)
        SELECT p.Id,N'Comércio Vitória de Demonstração',N'Vitória','ES',a.Nome,pr.Nome,pr.Unidade,p.Quantidade,t.Valor
        FROM dbo.Pedidos p JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
        JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId JOIN dbo.Titulos t ON t.PedidoId=p.Id
        WHERE p.Id=@pedido AND p.Tipo='V' AND p.Situacao='concluido';
    IF @@ROWCOUNT=0 THROW 50402,N'Selecione uma venda já expedida para gerar o documento de demonstração.',1;
    DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @id;
END;
GO
CREATE OR ALTER PROCEDURE dbo.CancelarDocumentoDemo @id int, @motivo nvarchar(200)
AS
BEGIN
    SET NOCOUNT ON;
    SET @motivo=LTRIM(RTRIM(@motivo));
    IF NULLIF(@motivo,N'') IS NULL THROW 50403,N'Informe o motivo do cancelamento.',1;
    UPDATE dbo.DocumentosDemonstracao SET CanceladoEm=SYSUTCDATETIME(),Motivo=@motivo
        WHERE Id=@id AND CanceladoEm IS NULL;
    IF @@ROWCOUNT=0 THROW 50404,N'Selecione um documento de demonstração ainda ativo.',1;
END;
GO
