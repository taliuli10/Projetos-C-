USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.Empresas',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Empresas(Id int IDENTITY PRIMARY KEY, Nome nvarchar(120) NOT NULL UNIQUE CHECK(LEN(LTRIM(RTRIM(Nome)))>0));
    CREATE TABLE dbo.Filiais(Id int IDENTITY PRIMARY KEY, EmpresaId int NOT NULL REFERENCES dbo.Empresas(Id),
        Nome nvarchar(80) NOT NULL CHECK(LEN(LTRIM(RTRIM(Nome)))>0),
        Municipio nvarchar(80) NOT NULL CHECK(LEN(LTRIM(RTRIM(Municipio)))>0),
        UF char(2) NOT NULL CHECK(UF IN ('AC','AL','AM','AP','BA','CE','DF','ES','GO','MA','MG','MS','MT','PA','PB','PE','PI','PR','RJ','RN','RO','RR','RS','SC','SE','SP','TO')),
        UNIQUE(EmpresaId,Nome));
    INSERT dbo.Empresas(Nome) VALUES(N'Comércio Vitória de Demonstração');
    INSERT dbo.Filiais(EmpresaId,Nome,Municipio,UF) VALUES(1,N'Matriz',N'Vitória','ES');
    ALTER TABLE dbo.Depositos ADD FilialId int NOT NULL DEFAULT 1 REFERENCES dbo.Filiais(Id);
END;
COMMIT;
GO
CREATE OR ALTER VIEW dbo.LocaisOperacionais AS
    SELECT d.Id, d.Nome AS Deposito,f.Nome AS Filial,e.Nome AS Empresa,f.Municipio,f.UF,
        CONCAT(e.Nome,N' / ',f.Nome,N' / ',d.Nome) AS Nome
    FROM dbo.Depositos d JOIN dbo.Filiais f ON f.Id=d.FilialId JOIN dbo.Empresas e ON e.Id=f.EmpresaId;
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
        SELECT p.Id,local.Empresa,local.Municipio,local.UF,a.Nome,pr.Nome,pr.Unidade,p.Quantidade,t.Valor
        FROM dbo.Pedidos p JOIN dbo.LocaisOperacionais local ON local.Id=p.DepositoId JOIN dbo.Parceiros a ON a.Id=p.ParceiroId
        JOIN dbo.Produtos pr ON pr.Id=p.ProdutoId JOIN dbo.Titulos t ON t.PedidoId=p.Id
        WHERE p.Id=@pedido AND p.Tipo='V' AND p.Situacao='concluido';
    IF @@ROWCOUNT=0 THROW 50402,N'Selecione uma venda já expedida para gerar o documento de demonstração.',1;
    DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @id;
END;
GO
