USE SistemaLogin;
GO
SET XACT_ABORT ON;
BEGIN TRAN;
IF TYPE_ID(N'dbo.ItensOrdem') IS NULL EXEC(N'CREATE TYPE dbo.ItensOrdem AS TABLE (
    ProdutoId int PRIMARY KEY,Quantidade decimal(12,3) NOT NULL,Preco decimal(12,2) NOT NULL,Desconto decimal(5,2) NOT NULL)');
IF OBJECT_ID(N'dbo.Ordens',N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Ordens(Id int IDENTITY PRIMARY KEY,Tipo char(1) NOT NULL CHECK(Tipo IN ('C','V')),
        ParceiroId int NOT NULL REFERENCES dbo.Parceiros(Id),DepositoId int NOT NULL REFERENCES dbo.Depositos(Id),
        Vencimento date NOT NULL,Situacao varchar(12) NOT NULL CHECK(Situacao IN ('aberta','reservada','concluida','cancelada')),
        CriadoEm datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME());
    CREATE TABLE dbo.OrdemItens(Id int IDENTITY PRIMARY KEY,OrdemId int NOT NULL REFERENCES dbo.Ordens(Id),
        ProdutoId int NOT NULL REFERENCES dbo.Produtos(Id),Unidade nvarchar(10) NOT NULL,Quantidade decimal(12,3) NOT NULL CHECK(Quantidade>0),
        Atendido decimal(12,3) NOT NULL DEFAULT 0, CHECK(Atendido>=0 AND Atendido<=Quantidade),
        Preco decimal(12,2) NOT NULL CHECK(Preco>0),Desconto decimal(5,2) NOT NULL CHECK(Desconto BETWEEN 0 AND 100),
        PrecoLiquido decimal(12,2) NOT NULL CHECK(PrecoLiquido>0), UNIQUE(OrdemId,ProdutoId));
    CREATE TABLE dbo.EntregasOrdem(PedidoId int PRIMARY KEY REFERENCES dbo.Pedidos(Id), ItemId int NOT NULL REFERENCES dbo.OrdemItens(Id),
        Solicitacao uniqueidentifier NOT NULL UNIQUE);
END;
COMMIT;
GO
CREATE OR ALTER PROCEDURE dbo.CriarOrdem @tipo char(1),@parceiro int,@deposito int,@vencimento date,@itens dbo.ItensOrdem READONLY,@novaOrdem int=NULL OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    IF NOT EXISTS(SELECT 1 FROM dbo.Parceiros WHERE Id=@parceiro AND ((@tipo='C' AND Fornecedor=1) OR (@tipo='V' AND Cliente=1)))
        THROW 50601,N'Selecione um parceiro compatível com a operação.',1;
    IF NOT EXISTS(SELECT 1 FROM @itens) OR EXISTS(SELECT 1 FROM @itens WHERE Quantidade<=0 OR Preco<=0 OR Desconto NOT BETWEEN 0 AND 100
        OR ROUND(Quantidade*ROUND(Preco*(1-Desconto/100.0),2),2)<=0)
        THROW 50602,N'Informe pelo menos um item válido com total líquido positivo.',1;
    INSERT dbo.Ordens(Tipo,ParceiroId,DepositoId,Vencimento,Situacao) VALUES(@tipo,@parceiro,@deposito,@vencimento,'aberta');
    DECLARE @id int=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.OrdemItens(OrdemId,ProdutoId,Unidade,Quantidade,Preco,Desconto,PrecoLiquido)
        SELECT @id,i.ProdutoId,p.Unidade,i.Quantidade,i.Preco,i.Desconto,ROUND(i.Preco*(1-i.Desconto/100.0),2)
        FROM @itens i JOIN dbo.Produtos p WITH(HOLDLOCK) ON p.Id=i.ProdutoId;
    IF @@ROWCOUNT<>(SELECT COUNT(*) FROM @itens) THROW 50602,N'Um dos produtos deixou de estar disponível.',1;
    COMMIT;
    IF @novaOrdem IS NULL SELECT @id;
    SET @novaOrdem=@id;
END;
GO
CREATE OR ALTER PROCEDURE dbo.AlterarOrdem @id int,@acao varchar(12)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @tipo char(1),@estado varchar(12),@dep int,@necessarios int;
    SELECT @tipo=Tipo,@estado=Situacao,@dep=DepositoId FROM dbo.Ordens WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id;
    SELECT @necessarios=COUNT(*) FROM dbo.OrdemItens WHERE OrdemId=@id AND Quantidade>Atendido;
    IF @acao='reservar' AND @tipo='V' AND @estado='aberta'
    BEGIN
        IF OBJECT_ID('dbo.VerificarAlcada') IS NOT NULL EXEC dbo.VerificarAlcada 'O',@id;
        UPDATE e SET Reservado=e.Reservado+i.Quantidade
            FROM dbo.Estoque e JOIN dbo.OrdemItens i ON i.ProdutoId=e.ProdutoId
            WHERE i.OrdemId=@id AND e.DepositoId=@dep AND e.Saldo-e.Reservado>=i.Quantidade;
        IF @@ROWCOUNT<>@necessarios THROW 50603,N'Saldo insuficiente em pelo menos um item. A reserva inteira foi desfeita.',1;
        UPDATE dbo.Ordens SET Situacao='reservada' WHERE Id=@id;
    END
    ELSE IF @acao='cancelar' AND @estado IN ('aberta','reservada')
    BEGIN
        IF @estado='reservada'
        BEGIN
            UPDATE e SET Reservado=e.Reservado-(i.Quantidade-i.Atendido)
                FROM dbo.Estoque e JOIN dbo.OrdemItens i ON i.ProdutoId=e.ProdutoId
                WHERE i.OrdemId=@id AND e.DepositoId=@dep AND i.Quantidade>i.Atendido AND e.Reservado>=i.Quantidade-i.Atendido;
            IF @@ROWCOUNT<>@necessarios THROW 50603,N'A reserva pendente não corresponde ao estoque.',1;
        END;
        UPDATE dbo.Ordens SET Situacao='cancelada' WHERE Id=@id;
    END
    ELSE THROW 50604,N'A ação não se aplica à situação desta ordem.',1;
    COMMIT;
END;
GO
CREATE OR ALTER PROCEDURE dbo.AtenderItemOrdem @item int,@quantidade decimal(12,3),@solicitacao uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRAN;
    DECLARE @anterior int;
    SELECT @anterior=PedidoId FROM dbo.EntregasOrdem WITH(UPDLOCK,HOLDLOCK) WHERE Solicitacao=@solicitacao;
    IF @anterior IS NOT NULL
    BEGIN
        IF NOT EXISTS(SELECT 1 FROM dbo.EntregasOrdem e JOIN dbo.Pedidos p ON p.Id=e.PedidoId
            WHERE e.PedidoId=@anterior AND e.ItemId=@item AND p.Quantidade=@quantidade)
            THROW 50605,N'A solicitação já foi usada para outra entrega.',1;
        COMMIT;
        RETURN;
    END;
    DECLARE @ordem int,@produto int,@total decimal(12,3),@feito decimal(12,3),@preco decimal(12,2),@unidade nvarchar(10);
    SELECT @ordem=OrdemId FROM dbo.OrdemItens WHERE Id=@item;
    DECLARE @situacao varchar(12),@tipo char(1),@parceiro int,@deposito int,@vencimento date;
    SELECT @situacao=Situacao,@tipo=Tipo,@parceiro=ParceiroId,@deposito=DepositoId,@vencimento=Vencimento
        FROM dbo.Ordens WITH(UPDLOCK,HOLDLOCK) WHERE Id=@ordem;
    IF @situacao IS NULL OR NOT ((@tipo='C' AND @situacao='aberta') OR (@tipo='V' AND @situacao='reservada'))
        THROW 50604,N'A compra deve estar aberta ou a venda reservada para atender o item.',1;
    IF OBJECT_ID('dbo.VerificarAlcada') IS NOT NULL EXEC dbo.VerificarAlcada 'O',@ordem;
    SELECT @produto=ProdutoId,@total=Quantidade,@feito=Atendido,@preco=PrecoLiquido,@unidade=Unidade FROM dbo.OrdemItens WHERE Id=@item;
    IF @quantidade IS NULL OR @quantidade<=0 OR @quantidade>@total-@feito
        THROW 50605,N'A quantidade deve ser positiva e caber no saldo pendente do item.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.Produtos WITH(HOLDLOCK) WHERE Id=@produto AND Unidade=@unidade)
        THROW 50605,N'A unidade atual difere da unidade pedida.',1;
    DECLARE @valor decimal(22,2)=ROUND((@feito+@quantidade)*@preco,2)-ROUND(@feito*@preco,2);
    IF @valor<=0 OR ROUND(@quantidade*@preco,2)<=0 OR
       (@feito+@quantidade<@total AND ROUND(@total*@preco,2)=ROUND((@feito+@quantidade)*@preco,2))
        THROW 50605,N'Agrupe as frações para que a entrega e o saldo pendente tenham valor de pelo menos um centavo.',1;
    INSERT dbo.Pedidos(Tipo,Situacao,ParceiroId,ProdutoId,DepositoId,Quantidade,Preco,Vencimento)
        VALUES(@tipo,CASE WHEN @tipo='V' THEN 'reservado' ELSE 'aberto' END,@parceiro,@produto,@deposito,@quantidade,@preco,@vencimento);
    DECLARE @pedido int=CONVERT(int,SCOPE_IDENTITY());
    INSERT dbo.EntregasOrdem(PedidoId,ItemId,Solicitacao) VALUES(@pedido,@item,@solicitacao);
    EXEC dbo.ProcessarPedido @pedido,'concluir';
    UPDATE dbo.Titulos SET Valor=@valor WHERE PedidoId=@pedido;
    UPDATE dbo.OrdemItens SET Atendido=Atendido+@quantidade WHERE Id=@item;
    IF NOT EXISTS(SELECT 1 FROM dbo.OrdemItens WHERE OrdemId=@ordem AND Quantidade>Atendido)
        UPDATE dbo.Ordens SET Situacao='concluida' WHERE Id=@ordem;
    COMMIT;
    SELECT @pedido;
END;
GO
