-- Script de creacion de bases de datos independientes para el modulo de seguridad distribuida

IF DB_ID('AuthDB') IS NULL
    CREATE DATABASE AuthDB;
GO

IF DB_ID('UsuariosDB') IS NULL
    CREATE DATABASE UsuariosDB;
GO

USE UsuariosDB;
GO

IF OBJECT_ID('dbo.Perfiles', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Perfiles (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UsuarioId NVARCHAR(100) NOT NULL,
        NombreCompleto NVARCHAR(150) NOT NULL,
        Correo NVARCHAR(200) NOT NULL,
        Telefono NVARCHAR(30) NULL,
        Direccion NVARCHAR(250) NULL,
        FechaCreacionUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME(),
        FechaActualizacionUtc DATETIME2 NULL
    );

    CREATE UNIQUE INDEX IX_Perfiles_UsuarioId ON dbo.Perfiles (UsuarioId);
END
GO

IF DB_ID('NotificacionesDB') IS NULL
    CREATE DATABASE NotificacionesDB;
GO

USE NotificacionesDB;
GO

IF OBJECT_ID('dbo.EnviosCorreo', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnviosCorreo (
        Id INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        UsuarioId NVARCHAR(100) NOT NULL,
        Destinatario NVARCHAR(200) NOT NULL,
        Tipo NVARCHAR(50) NOT NULL,
        Asunto NVARCHAR(200) NOT NULL,
        Estado NVARCHAR(30) NOT NULL,
        DetalleError NVARCHAR(500) NULL,
        FechaEnvioUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
GO
