IF DB_ID(N'SistemaLogin') IS NULL
    CREATE DATABASE SistemaLogin;
GO
USE SistemaLogin;
GO

SET XACT_ABORT ON;
BEGIN TRAN;

IF OBJECT_ID(N'dbo.Usuarios', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Usuarios (
        id int IDENTITY(1,1) CONSTRAINT PK_Usuarios PRIMARY KEY,
        usuario varchar(50) NOT NULL CONSTRAINT UQ_Usuarios_Usuario UNIQUE,
        senha varchar(255) NOT NULL,
        nivelAcesso varchar(20) NOT NULL CONSTRAINT DF_Usuarios_Nivel DEFAULT 'pendente',
        nomeUsuario varchar(255) NULL
    );
END;

IF COL_LENGTH(N'dbo.Usuarios', N'TentativasFalhas') IS NULL
    ALTER TABLE dbo.Usuarios ADD TentativasFalhas int NOT NULL
        CONSTRAINT DF_Usuarios_TentativasFalhas DEFAULT 0;

IF COL_LENGTH(N'dbo.Usuarios', N'BloqueadoAteUtc') IS NULL
    ALTER TABLE dbo.Usuarios ADD BloqueadoAteUtc datetime2(0) NULL;

IF OBJECT_ID(N'dbo.Auditoria', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Auditoria (
        Id bigint IDENTITY(1,1) CONSTRAINT PK_Auditoria PRIMARY KEY,
        UsuarioId int NOT NULL CONSTRAINT FK_Auditoria_Usuarios REFERENCES dbo.Usuarios(id),
        Acao varchar(80) NOT NULL,
        Referencia int NOT NULL,
        DataUtc datetime2(0) NOT NULL CONSTRAINT DF_Auditoria_DataUtc DEFAULT SYSUTCDATETIME()
    );
END;

COMMIT;
GO
