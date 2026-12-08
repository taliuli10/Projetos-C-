USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.Categorias', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Categorias (Id int IDENTITY PRIMARY KEY, Nome nvarchar(80) NOT NULL UNIQUE CHECK (LEN(LTRIM(RTRIM(Nome)))>0));
    INSERT dbo.Categorias(Nome) VALUES (N'Geral');
END;
IF OBJECT_ID(N'dbo.Unidades', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Unidades (Id int IDENTITY PRIMARY KEY, Sigla nvarchar(10) NOT NULL UNIQUE CHECK (LEN(LTRIM(RTRIM(Sigla)))>0),
        Nome nvarchar(80) NOT NULL CHECK (LEN(LTRIM(RTRIM(Nome)))>0));
    INSERT dbo.Unidades(Sigla,Nome) VALUES (N'UN',N'Unidade');
END;
IF COL_LENGTH(N'dbo.Produtos',N'Categoria') IS NULL
    ALTER TABLE dbo.Produtos ADD Categoria nvarchar(80) NOT NULL DEFAULT N'Geral' REFERENCES dbo.Categorias(Nome);
IF COL_LENGTH(N'dbo.Produtos',N'Unidade') IS NULL
    ALTER TABLE dbo.Produtos ADD Unidade nvarchar(10) NOT NULL DEFAULT N'UN' REFERENCES dbo.Unidades(Sigla);
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.SalvarProduto @id int, @codigo nvarchar(30), @nome nvarchar(120),
    @preco decimal(12,2), @categoria nvarchar(80), @unidade nvarchar(10)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF @id IS NULL
    BEGIN
        INSERT dbo.Produtos(Codigo,Nome,Preco,Categoria,Unidade)
            VALUES(@codigo,@nome,@preco,@categoria,@unidade);
        SET @id=CONVERT(int,SCOPE_IDENTITY());
    END
    ELSE
    BEGIN
        DECLARE @anterior nvarchar(10);
        SELECT @anterior=Unidade FROM dbo.Produtos WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id;
        IF @anterior IS NULL THROW 50302,N'O produto selecionado já não está disponível.',1;
        IF @unidade<>@anterior AND (
            EXISTS (SELECT 1 FROM dbo.Pedidos WITH (HOLDLOCK) WHERE ProdutoId=@id)
            OR EXISTS (SELECT 1 FROM dbo.Estoque WITH (HOLDLOCK) WHERE ProdutoId=@id)
        ) THROW 50301,N'Este produto já possui estoque ou pedidos. Cadastre outro código para mudar a unidade.',1;
        IF @unidade<>@anterior AND OBJECT_ID(N'dbo.OrdemItens',N'U') IS NOT NULL
        BEGIN
            IF EXISTS(SELECT 1 FROM dbo.OrdemItens WITH (HOLDLOCK) WHERE ProdutoId=@id)
                THROW 50301,N'Produto usado em uma ordem. Cadastre outro código para mudar a unidade.',1;
        END;
        UPDATE dbo.Produtos SET Codigo=@codigo,Nome=@nome,Preco=@preco,Categoria=@categoria,Unidade=@unidade WHERE Id=@id;
    END;
    COMMIT;
    SELECT @id;
END;
GO
