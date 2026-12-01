USE SistemaLogin;
GO

IF OBJECT_ID(N'dbo.Produtos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Produtos (
        Id int IDENTITY(1,1) CONSTRAINT PK_Produtos PRIMARY KEY,
        Codigo nvarchar(30) NOT NULL CONSTRAINT UQ_Produtos_Codigo UNIQUE,
        Nome nvarchar(120) NOT NULL,
        Preco decimal(12,2) NOT NULL CONSTRAINT CK_Produtos_Preco CHECK (Preco >= 0)
    );
END;
GO
