USE SistemaLogin; 
GO

CREATE TABLE Usuarios (
    id int primary key identity(1,1),
    usuario varchar(50) not null unique,
    senha varchar(255) not null,
    nivelAcesso varchar(20) default 'usuario',
    ultimoLog datetime,
    nomeUsuario varchar(255)
);
GO

-- Inserindo o admin para teste
INSERT INTO Usuarios (usuario, senha, nivelAcesso, nomeUsuario)
VALUES ('admin', 'admin123', 'admin', 'Administrador do Sistema');