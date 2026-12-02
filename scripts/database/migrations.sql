IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE SEQUENCE [AuthorizationIds] START WITH 1 INCREMENT BY 1 MINVALUE 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [Intermediaries] (
        [Id] int NOT NULL IDENTITY,
        [DocumentNumber] varchar(20) NOT NULL,
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Intermediaries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [ProviderTypes] (
        [Id] int NOT NULL IDENTITY,
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_ProviderTypes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [ServiceTypes] (
        [Id] int NOT NULL IDENTITY,
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_ServiceTypes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [Policyholders] (
        [Id] int NOT NULL IDENTITY,
        [TaxId] varchar(20) NOT NULL,
        [IntermediaryId] int NULL,
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Policyholders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Policyholders_Intermediaries_IntermediaryId] FOREIGN KEY ([IntermediaryId]) REFERENCES [Intermediaries] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [Providers] (
        [Id] int NOT NULL IDENTITY,
        [ProviderTypeId] int NOT NULL,
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Providers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Providers_ProviderTypes_ProviderTypeId] FOREIGN KEY ([ProviderTypeId]) REFERENCES [ProviderTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [CostSharingPolicies] (
        [Id] int NOT NULL IDENTITY,
        [ServiceTypeId] int NULL,
        [InsurerPercentage] decimal(5,2) NOT NULL,
        [ValidFrom] date NOT NULL,
        [ValidTo] date NULL,
        CONSTRAINT [PK_CostSharingPolicies] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CostSharingPolicies_InsurerPercentage] CHECK ([InsurerPercentage] BETWEEN 0 AND 100),
        CONSTRAINT [CK_CostSharingPolicies_Validity] CHECK ([ValidTo] IS NULL OR [ValidTo] >= [ValidFrom]),
        CONSTRAINT [FK_CostSharingPolicies_ServiceTypes_ServiceTypeId] FOREIGN KEY ([ServiceTypeId]) REFERENCES [ServiceTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [ProviderTypeServiceTypes] (
        [ProviderTypeId] int NOT NULL,
        [ServiceTypeId] int NOT NULL,
        CONSTRAINT [PK_ProviderTypeServiceTypes] PRIMARY KEY ([ProviderTypeId], [ServiceTypeId]),
        CONSTRAINT [FK_ProviderTypeServiceTypes_ProviderTypes_ProviderTypeId] FOREIGN KEY ([ProviderTypeId]) REFERENCES [ProviderTypes] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ProviderTypeServiceTypes_ServiceTypes_ServiceTypeId] FOREIGN KEY ([ServiceTypeId]) REFERENCES [ServiceTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [Affiliates] (
        [Id] int NOT NULL IDENTITY,
        [AffiliateNumber] varchar(20) NOT NULL,
        [DocumentNumber] varchar(20) NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [BirthDate] date NOT NULL,
        [PolicyholderId] int NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Affiliates] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Affiliates_Policyholders_PolicyholderId] FOREIGN KEY ([PolicyholderId]) REFERENCES [Policyholders] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [Authorizations] (
        [Id] bigint NOT NULL,
        [Number] varchar(20) NOT NULL,
        [AffiliateId] int NOT NULL,
        [ProviderId] int NOT NULL,
        [PolicyholderId] int NOT NULL,
        [IntermediaryId] int NULL,
        [AuthorizationDate] date NOT NULL,
        [Diagnosis] nvarchar(500) NULL,
        [Notes] nvarchar(1000) NULL,
        [Status] tinyint NOT NULL,
        [DeactivationReason] nvarchar(500) NULL,
        [DeactivatedAt] datetimeoffset NULL,
        [TotalClaimedAmount] decimal(18,2) NOT NULL,
        [TotalInsurerAmount] decimal(18,2) NOT NULL,
        [TotalAffiliateAmount] decimal(18,2) NOT NULL,
        [IdempotencyKey] varchar(100) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CreatedBy] nvarchar(100) NOT NULL,
        [ModifiedAt] datetimeoffset NULL,
        [ModifiedBy] nvarchar(100) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Authorizations] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Authorizations_Amounts] CHECK ([TotalClaimedAmount] >= 0 AND [TotalInsurerAmount] >= 0 AND [TotalAffiliateAmount] >= 0 AND [TotalInsurerAmount] + [TotalAffiliateAmount] = [TotalClaimedAmount]),
        CONSTRAINT [CK_Authorizations_Deactivation] CHECK ([Status] <> 2 OR ([DeactivationReason] IS NOT NULL AND [DeactivatedAt] IS NOT NULL)),
        CONSTRAINT [CK_Authorizations_Status] CHECK ([Status] IN (1, 2)),
        CONSTRAINT [FK_Authorizations_Affiliates_AffiliateId] FOREIGN KEY ([AffiliateId]) REFERENCES [Affiliates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Authorizations_Intermediaries_IntermediaryId] FOREIGN KEY ([IntermediaryId]) REFERENCES [Intermediaries] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Authorizations_Policyholders_PolicyholderId] FOREIGN KEY ([PolicyholderId]) REFERENCES [Policyholders] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Authorizations_Providers_ProviderId] FOREIGN KEY ([ProviderId]) REFERENCES [Providers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE TABLE [AuthorizationDetails] (
        [Id] bigint NOT NULL IDENTITY,
        [AuthorizationId] bigint NOT NULL,
        [ServiceTypeId] int NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [ClaimedAmount] decimal(18,2) NOT NULL,
        [InsurerPercentage] decimal(5,2) NOT NULL,
        [InsurerAmount] decimal(18,2) NOT NULL,
        [AffiliateAmount] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_AuthorizationDetails] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AuthorizationDetails_Amounts] CHECK ([ClaimedAmount] > 0 AND [InsurerAmount] >= 0 AND [AffiliateAmount] >= 0 AND [InsurerAmount] + [AffiliateAmount] = [ClaimedAmount]),
        CONSTRAINT [CK_AuthorizationDetails_InsurerPercentage] CHECK ([InsurerPercentage] BETWEEN 0 AND 100),
        CONSTRAINT [FK_AuthorizationDetails_Authorizations_AuthorizationId] FOREIGN KEY ([AuthorizationId]) REFERENCES [Authorizations] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AuthorizationDetails_ServiceTypes_ServiceTypeId] FOREIGN KEY ([ServiceTypeId]) REFERENCES [ServiceTypes] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'InsurerPercentage', N'ServiceTypeId', N'ValidFrom', N'ValidTo') AND [object_id] = OBJECT_ID(N'[CostSharingPolicies]'))
        SET IDENTITY_INSERT [CostSharingPolicies] ON;
    EXEC(N'INSERT INTO [CostSharingPolicies] ([Id], [InsurerPercentage], [ServiceTypeId], [ValidFrom], [ValidTo])
    VALUES (1, 70.0, NULL, ''2020-01-01'', NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'InsurerPercentage', N'ServiceTypeId', N'ValidFrom', N'ValidTo') AND [object_id] = OBJECT_ID(N'[CostSharingPolicies]'))
        SET IDENTITY_INSERT [CostSharingPolicies] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'DocumentNumber', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Intermediaries]'))
        SET IDENTITY_INSERT [Intermediaries] ON;
    EXEC(N'INSERT INTO [Intermediaries] ([Id], [Code], [DocumentNumber], [IsActive], [Name])
    VALUES (1, ''INT-001'', ''130000001'', CAST(1 AS bit), N''Corredores del Caribe''),
    (2, ''INT-002'', ''130000002'', CAST(1 AS bit), N''Asesores Médicos Asociados''),
    (3, ''INT-003'', ''130000003'', CAST(1 AS bit), N''Corredora Nacional de Seguros'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'DocumentNumber', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[Intermediaries]'))
        SET IDENTITY_INSERT [Intermediaries] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IntermediaryId', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[Policyholders]'))
        SET IDENTITY_INSERT [Policyholders] ON;
    EXEC(N'INSERT INTO [Policyholders] ([Id], [Code], [IntermediaryId], [IsActive], [Name], [TaxId])
    VALUES (5, ''POL-005'', NULL, CAST(1 AS bit), N''Cliente Directo SRL'', ''101000005'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IntermediaryId', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[Policyholders]'))
        SET IDENTITY_INSERT [Policyholders] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[ProviderTypes]'))
        SET IDENTITY_INSERT [ProviderTypes] ON;
    EXEC(N'INSERT INTO [ProviderTypes] ([Id], [Code], [IsActive], [Name])
    VALUES (1, ''PHY'', CAST(1 AS bit), N''Médico''),
    (2, ''PHA'', CAST(1 AS bit), N''Farmacia''),
    (3, ''CLI'', CAST(1 AS bit), N''Clínica''),
    (4, ''LAB'', CAST(1 AS bit), N''Laboratorio'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[ProviderTypes]'))
        SET IDENTITY_INSERT [ProviderTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[ServiceTypes]'))
        SET IDENTITY_INSERT [ServiceTypes] ON;
    EXEC(N'INSERT INTO [ServiceTypes] ([Id], [Code], [IsActive], [Name])
    VALUES (1, ''CONS'', CAST(1 AS bit), N''Consulta''),
    (2, ''EMER'', CAST(1 AS bit), N''Emergencia''),
    (3, ''HOSP'', CAST(1 AS bit), N''Hospitalización''),
    (4, ''LAB'', CAST(1 AS bit), N''Laboratorio''),
    (5, ''IMG'', CAST(1 AS bit), N''Imágenes''),
    (6, ''MED'', CAST(1 AS bit), N''Medicamentos'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[ServiceTypes]'))
        SET IDENTITY_INSERT [ServiceTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AffiliateNumber', N'BirthDate', N'DocumentNumber', N'FirstName', N'IsActive', N'LastName', N'PolicyholderId') AND [object_id] = OBJECT_ID(N'[Affiliates]'))
        SET IDENTITY_INSERT [Affiliates] ON;
    EXEC(N'INSERT INTO [Affiliates] ([Id], [AffiliateNumber], [BirthDate], [DocumentNumber], [FirstName], [IsActive], [LastName], [PolicyholderId])
    VALUES (5, ''AF-000005'', ''1970-06-06'', ''40200000005'', N''Rosa'', CAST(1 AS bit), N''Gómez'', 5),
    (10, ''AF-000010'', ''1980-11-11'', ''40200000010'', N''Miguel'', CAST(1 AS bit), N''Ramírez'', 5),
    (15, ''AF-000015'', ''1990-04-16'', ''40200000015'', N''Lucía'', CAST(1 AS bit), N''Santana'', 5),
    (20, ''AF-000020'', ''2000-09-21'', ''40200000020'', N''Ramón'', CAST(0 AS bit), N''Batista'', 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AffiliateNumber', N'BirthDate', N'DocumentNumber', N'FirstName', N'IsActive', N'LastName', N'PolicyholderId') AND [object_id] = OBJECT_ID(N'[Affiliates]'))
        SET IDENTITY_INSERT [Affiliates] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IntermediaryId', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[Policyholders]'))
        SET IDENTITY_INSERT [Policyholders] ON;
    EXEC(N'INSERT INTO [Policyholders] ([Id], [Code], [IntermediaryId], [IsActive], [Name], [TaxId])
    VALUES (1, ''POL-001'', 1, CAST(1 AS bit), N''Constructora Horizonte SRL'', ''101000001''),
    (2, ''POL-002'', 1, CAST(1 AS bit), N''Alimentos del Valle SA'', ''101000002''),
    (3, ''POL-003'', 2, CAST(1 AS bit), N''Tecnologías Integradas SRL'', ''101000003''),
    (4, ''POL-004'', 3, CAST(1 AS bit), N''Colegio San Martín'', ''101000004'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IntermediaryId', N'IsActive', N'Name', N'TaxId') AND [object_id] = OBJECT_ID(N'[Policyholders]'))
        SET IDENTITY_INSERT [Policyholders] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'ProviderTypeId', N'ServiceTypeId') AND [object_id] = OBJECT_ID(N'[ProviderTypeServiceTypes]'))
        SET IDENTITY_INSERT [ProviderTypeServiceTypes] ON;
    EXEC(N'INSERT INTO [ProviderTypeServiceTypes] ([ProviderTypeId], [ServiceTypeId])
    VALUES (1, 1),
    (2, 6),
    (3, 1),
    (3, 2),
    (3, 3),
    (3, 4),
    (3, 5),
    (4, 4),
    (4, 5)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'ProviderTypeId', N'ServiceTypeId') AND [object_id] = OBJECT_ID(N'[ProviderTypeServiceTypes]'))
        SET IDENTITY_INSERT [ProviderTypeServiceTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ProviderTypeId') AND [object_id] = OBJECT_ID(N'[Providers]'))
        SET IDENTITY_INSERT [Providers] ON;
    EXEC(N'INSERT INTO [Providers] ([Id], [Code], [IsActive], [Name], [ProviderTypeId])
    VALUES (1, ''PRV-001'', CAST(1 AS bit), N''Dr. Juan Martínez'', 1),
    (2, ''PRV-002'', CAST(1 AS bit), N''Dra. Carmen Reyes'', 1),
    (3, ''PRV-003'', CAST(1 AS bit), N''Farmacia Central'', 2),
    (4, ''PRV-004'', CAST(1 AS bit), N''Farmacia La Salud'', 2),
    (5, ''PRV-005'', CAST(1 AS bit), N''Clínica Santa Lucía'', 3),
    (6, ''PRV-006'', CAST(1 AS bit), N''Centro Médico del Este'', 3),
    (7, ''PRV-007'', CAST(1 AS bit), N''Hospital Metropolitano'', 3),
    (8, ''PRV-008'', CAST(1 AS bit), N''Laboratorio Clínico Referencia'', 4),
    (9, ''PRV-009'', CAST(1 AS bit), N''Laboratorio Diagnóstico Integral'', 4),
    (10, ''PRV-010'', CAST(0 AS bit), N''Clínica Cerrada (inactiva)'', 3)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Code', N'IsActive', N'Name', N'ProviderTypeId') AND [object_id] = OBJECT_ID(N'[Providers]'))
        SET IDENTITY_INSERT [Providers] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AffiliateNumber', N'BirthDate', N'DocumentNumber', N'FirstName', N'IsActive', N'LastName', N'PolicyholderId') AND [object_id] = OBJECT_ID(N'[Affiliates]'))
        SET IDENTITY_INSERT [Affiliates] ON;
    EXEC(N'INSERT INTO [Affiliates] ([Id], [AffiliateNumber], [BirthDate], [DocumentNumber], [FirstName], [IsActive], [LastName], [PolicyholderId])
    VALUES (1, ''AF-000001'', ''1962-02-02'', ''40200000001'', N''Ana'', CAST(1 AS bit), N''Pérez'', 1),
    (2, ''AF-000002'', ''1964-03-03'', ''40200000002'', N''Luis'', CAST(1 AS bit), N''García'', 2),
    (3, ''AF-000003'', ''1966-04-04'', ''40200000003'', N''María'', CAST(1 AS bit), N''Rodríguez'', 3),
    (4, ''AF-000004'', ''1968-05-05'', ''40200000004'', N''Carlos'', CAST(1 AS bit), N''Martínez'', 4),
    (6, ''AF-000006'', ''1972-07-07'', ''40200000006'', N''José'', CAST(1 AS bit), N''Díaz'', 1),
    (7, ''AF-000007'', ''1974-08-08'', ''40200000007'', N''Laura'', CAST(1 AS bit), N''Hernández'', 2),
    (8, ''AF-000008'', ''1976-09-09'', ''40200000008'', N''Pedro'', CAST(1 AS bit), N''Jiménez'', 3),
    (9, ''AF-000009'', ''1978-10-10'', ''40200000009'', N''Carmen'', CAST(1 AS bit), N''Torres'', 4),
    (11, ''AF-000011'', ''1982-12-12'', ''40200000011'', N''Elena'', CAST(1 AS bit), N''Castillo'', 1),
    (12, ''AF-000012'', ''1984-01-13'', ''40200000012'', N''Jorge'', CAST(1 AS bit), N''Morales'', 2),
    (13, ''AF-000013'', ''1986-02-14'', ''40200000013'', N''Isabel'', CAST(1 AS bit), N''Reyes'', 3),
    (14, ''AF-000014'', ''1988-03-15'', ''40200000014'', N''Rafael'', CAST(1 AS bit), N''Vargas'', 4),
    (16, ''AF-000016'', ''1992-05-17'', ''40200000016'', N''Andrés'', CAST(1 AS bit), N''Rosario'', 1),
    (17, ''AF-000017'', ''1994-06-18'', ''40200000017'', N''Patricia'', CAST(1 AS bit), N''Medina'', 2),
    (18, ''AF-000018'', ''1996-07-19'', ''40200000018'', N''Fernando'', CAST(1 AS bit), N''Guzmán'', 3),
    (19, ''AF-000019'', ''1998-08-20'', ''40200000019'', N''Sofía'', CAST(1 AS bit), N''Peña'', 4)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'AffiliateNumber', N'BirthDate', N'DocumentNumber', N'FirstName', N'IsActive', N'LastName', N'PolicyholderId') AND [object_id] = OBJECT_ID(N'[Affiliates]'))
        SET IDENTITY_INSERT [Affiliates] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Affiliates_AffiliateNumber] ON [Affiliates] ([AffiliateNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Affiliates_DocumentNumber] ON [Affiliates] ([DocumentNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Affiliates_PolicyholderId] ON [Affiliates] ([PolicyholderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuthorizationDetails_AuthorizationId] ON [AuthorizationDetails] ([AuthorizationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuthorizationDetails_ServiceTypeId] ON [AuthorizationDetails] ([ServiceTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_AffiliateId_AuthorizationDate_Id] ON [Authorizations] ([AffiliateId], [AuthorizationDate] DESC, [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_AuthorizationDate_Id] ON [Authorizations] ([AuthorizationDate] DESC, [Id] DESC) INCLUDE ([Number], [AffiliateId], [ProviderId], [PolicyholderId], [Status], [TotalClaimedAmount], [TotalInsurerAmount], [TotalAffiliateAmount]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Authorizations_IdempotencyKey] ON [Authorizations] ([IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_IntermediaryId_AuthorizationDate_Id] ON [Authorizations] ([IntermediaryId], [AuthorizationDate] DESC, [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Authorizations_Number] ON [Authorizations] ([Number]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_PolicyholderId_AuthorizationDate_Id] ON [Authorizations] ([PolicyholderId], [AuthorizationDate] DESC, [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_ProviderId_AuthorizationDate_Id] ON [Authorizations] ([ProviderId], [AuthorizationDate] DESC, [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Authorizations_Status_AuthorizationDate_Id] ON [Authorizations] ([Status], [AuthorizationDate] DESC, [Id] DESC);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CostSharingPolicies_ServiceTypeId_ValidFrom] ON [CostSharingPolicies] ([ServiceTypeId], [ValidFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Intermediaries_Code] ON [Intermediaries] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Intermediaries_DocumentNumber] ON [Intermediaries] ([DocumentNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Policyholders_Code] ON [Policyholders] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Policyholders_IntermediaryId] ON [Policyholders] ([IntermediaryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Policyholders_TaxId] ON [Policyholders] ([TaxId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Providers_Code] ON [Providers] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Providers_ProviderTypeId] ON [Providers] ([ProviderTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProviderTypes_Code] ON [ProviderTypes] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ProviderTypeServiceTypes_ServiceTypeId] ON [ProviderTypeServiceTypes] ([ServiceTypeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ServiceTypes_Code] ON [ServiceTypes] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202035129_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202035129_InitialCreate', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202171420_AddOutbox'
)
BEGIN
    CREATE TABLE [OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [RoutingKey] varchar(150) NOT NULL,
        [Payload] nvarchar(max) NOT NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        [CorrelationId] varchar(64) NULL,
        [Attempts] int NOT NULL,
        [NextAttemptAt] datetimeoffset NOT NULL,
        [LockedUntil] datetimeoffset NULL,
        [ProcessedAt] datetimeoffset NULL,
        [LastError] nvarchar(1000) NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202171420_AddOutbox'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Pending] ON [OutboxMessages] ([NextAttemptAt], [OccurredAt]) WHERE [ProcessedAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202171420_AddOutbox'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202171420_AddOutbox', N'10.0.15');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202174331_AddOutboxTraceParent'
)
BEGIN
    ALTER TABLE [OutboxMessages] ADD [TraceParent] varchar(64) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202174331_AddOutboxTraceParent'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202174331_AddOutboxTraceParent', N'10.0.15');
END;

COMMIT;
GO

