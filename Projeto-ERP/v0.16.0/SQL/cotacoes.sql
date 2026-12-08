USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF OBJECT_ID(N'dbo.Cotacoes',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Cotacoes (Id int IDENTITY PRIMARY KEY,ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),
        DepositoId int NOT NULL REFERENCES dbo.Depositos(Id),Quantidade decimal(12,3) NOT NULL CHECK(Quantidade>0),
        Unidade nvarchar(10) NOT NULL,Vencimento date NOT NULL,OrdemId int NULL REFERENCES dbo.Ordens(Id));
    CREATE TABLE dbo.Propostas (Id int IDENTITY PRIMARY KEY,CotacaoId int NOT NULL REFERENCES dbo.Cotacoes(Id),
        FornecedorId int NOT NULL REFERENCES dbo.Parceiros(Id),Preco decimal(12,2) NOT NULL CHECK(Preco>0),
        UNIQUE(CotacaoId,FornecedorId));
    CREATE TABLE dbo.Aprovacoes (Id int IDENTITY PRIMARY KEY,Origem char(1) NOT NULL CHECK(Origem IN ('O','P')),
        Referencia int NOT NULL,UsuarioId int NOT NULL REFERENCES dbo.Usuarios(id),Valor decimal(28,2) NOT NULL,
        DataUtc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(), UNIQUE(Origem,Referencia));
    CREATE TABLE dbo.Alcada (Id int PRIMARY KEY CHECK(Id=1),Limite decimal(22,2) NOT NULL CHECK(Limite>0));
    INSERT dbo.Alcada VALUES(1,10000);
END;
COMMIT;
GO
CREATE OR ALTER VIEW dbo.DocumentosParaAlcada AS
    SELECT 'O' AS Origem,o.Id,SUM(ROUND(i.Quantidade*i.PrecoLiquido,2)) AS Valor
    FROM dbo.Ordens o JOIN dbo.OrdemItens i ON i.OrdemId=o.Id WHERE o.Situacao IN ('aberta','reservada') GROUP BY o.Id
    UNION ALL
    SELECT 'P',Id,ROUND(Quantidade*Preco,2) FROM dbo.Pedidos WHERE Situacao IN ('aberto','reservado')
        AND NOT EXISTS(SELECT 1 FROM dbo.EntregasOrdem e WHERE e.PedidoId=dbo.Pedidos.Id);
GO
CREATE OR ALTER PROCEDURE dbo.VerificarAlcada @origem char(1),@id int
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(SELECT 1 FROM dbo.DocumentosParaAlcada d CROSS JOIN dbo.Alcada l
        WHERE d.Origem=@origem AND d.Id=@id AND d.Valor>=l.Limite AND NOT EXISTS(
        SELECT 1 FROM dbo.Aprovacoes a WHERE a.Origem=@origem AND a.Referencia=@id AND a.Valor=d.Valor))
        THROW 50801,N'O total atingiu a alçada. Solicite a aprovação de um administrador.',1;
END;
GO
CREATE OR ALTER PROCEDURE dbo.AprovarDocumento @origem char(1),@id int,@usuario int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF NOT EXISTS(SELECT 1 FROM dbo.Usuarios WITH(HOLDLOCK) WHERE id=@usuario AND nivelAcesso='administrador')
        THROW 50802,N'Somente um administrador pode aprovar.',1;
    IF EXISTS(SELECT 1 FROM dbo.Aprovacoes WITH(UPDLOCK,HOLDLOCK) WHERE Origem=@origem AND Referencia=@id)
        THROW 50803,N'Este documento já foi aprovado.',1;
    INSERT dbo.Aprovacoes(Origem,Referencia,UsuarioId,Valor)
        SELECT d.Origem,d.Id,@usuario,d.Valor FROM dbo.DocumentosParaAlcada d CROSS JOIN dbo.Alcada l
        WHERE d.Origem=@origem AND d.Id=@id AND d.Valor>=l.Limite;
    IF @@ROWCOUNT=0 THROW 50803,N'Selecione um documento pendente de aprovação.',1;
    DECLARE @aprovacao int=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @aprovacao;
END;
GO
CREATE OR ALTER PROCEDURE dbo.RegistrarProposta @cotacao int,@fornecedor int,@preco decimal(12,2)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF NOT EXISTS(SELECT 1 FROM dbo.Cotacoes WITH(UPDLOCK,HOLDLOCK) WHERE Id=@cotacao AND OrdemId IS NULL)
        THROW 50804,N'Selecione uma cotação aberta.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Parceiros WHERE Id=@fornecedor AND Fornecedor=1) OR ISNULL(@preco,0)<=0
        THROW 50804,N'Confira o fornecedor e o preço da proposta.',1;
    IF EXISTS(SELECT 1 FROM dbo.Propostas WHERE CotacaoId=@cotacao AND FornecedorId=@fornecedor)
        THROW 50804,N'Este fornecedor já enviou uma proposta para a cotação.',1;
    INSERT dbo.Propostas(CotacaoId,FornecedorId,Preco) VALUES(@cotacao,@fornecedor,@preco);
    DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
    COMMIT;
    SELECT @id;
END;
GO
CREATE OR ALTER PROCEDURE dbo.ConverterProposta @proposta int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @itens dbo.ItensOrdem,@cotacao int,@fornecedor int,@dep int,@vence date,@id int=0;
    SELECT @cotacao=c.Id,@fornecedor=p.FornecedorId,@dep=c.DepositoId,@vence=c.Vencimento
        FROM dbo.Cotacoes c WITH(UPDLOCK,HOLDLOCK) JOIN dbo.Propostas p ON p.CotacaoId=c.Id
        JOIN dbo.Produtos pr ON pr.Id=c.ProdutoId AND pr.Unidade=c.Unidade WHERE p.Id=@proposta AND c.OrdemId IS NULL;
    IF @cotacao IS NULL THROW 50804,N'A cotação está encerrada, indisponível ou a unidade do produto mudou.',1;
    INSERT @itens SELECT c.ProdutoId,c.Quantidade,p.Preco,0 FROM dbo.Cotacoes c JOIN dbo.Propostas p ON p.CotacaoId=c.Id WHERE p.Id=@proposta;
    EXEC dbo.CriarOrdem 'C',@fornecedor,@dep,@vence,@itens,@novaOrdem=@id OUTPUT;
    UPDATE dbo.Cotacoes SET OrdemId=@id WHERE Id=@cotacao;
    COMMIT;
    SELECT @id;
END;
GO
