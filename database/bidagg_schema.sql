IF OBJECT_ID(N'[bidagg].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'bidagg') IS NULL EXEC(N'CREATE SCHEMA [bidagg];');
    CREATE TABLE [bidagg].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    IF SCHEMA_ID(N'bidagg') IS NULL EXEC(N'CREATE SCHEMA [bidagg];');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE SEQUENCE [bidagg].[InvoiceNumbers] AS int START WITH 1001 INCREMENT BY 1 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[AuditEvents] (
        [Id] bigint NOT NULL IDENTITY,
        [At] datetime2 NOT NULL,
        [Actor] nvarchar(256) NOT NULL,
        [Action] nvarchar(60) NOT NULL,
        [ProjectId] int NULL,
        [InvitationId] int NULL,
        [FirmId] int NULL,
        [Detail] nvarchar(max) NULL,
        CONSTRAINT [PK_AuditEvents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Firms] (
        [Id] int NOT NULL IDENTITY,
        [CobidId] nvarchar(40) NOT NULL,
        [LegalName] nvarchar(200) NOT NULL,
        [ContactName] nvarchar(150) NULL,
        [Email] nvarchar(254) NULL,
        [Phone] nvarchar(50) NULL,
        [County] nvarchar(80) NULL,
        [EmailOverride] nvarchar(254) NULL,
        [PhoneOverride] nvarchar(50) NULL,
        [OptedOutAt] datetime2 NULL,
        [PreferredTradeIds] nvarchar(max) NULL,
        [PreferredCounties] nvarchar(max) NULL,
        [LastImportedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Firms] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[PlanRooms] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(150) NOT NULL,
        [ContactName] nvarchar(150) NULL,
        [Email] nvarchar(254) NOT NULL,
        [BillingAddress] nvarchar(500) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_PlanRooms] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Projects] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(200) NOT NULL,
        [Owner] nvarchar(200) NOT NULL,
        [County] nvarchar(80) NULL,
        [BidAt] datetime2 NOT NULL,
        [FundingProgram] nvarchar(120) NULL,
        [GoalPercent] decimal(5,2) NULL,
        [EstimateBracket] nvarchar(60) NULL,
        [PlansUrl] nvarchar(1000) NULL,
        [ResponseDeadline] datetime2 NOT NULL,
        [OutreachStartedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Projects] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[ReportPrices] (
        [ReportType] nvarchar(20) NOT NULL,
        [Amount] decimal(9,2) NULL,
        CONSTRAINT [PK_ReportPrices] PRIMARY KEY ([ReportType])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Trades] (
        [Id] int NOT NULL IDENTITY,
        [Division] nchar(2) NOT NULL,
        [Name] nvarchar(80) NOT NULL,
        CONSTRAINT [PK_Trades] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Certifications] (
        [FirmId] int NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [Active] bit NOT NULL,
        [LastCheckedOn] date NOT NULL,
        CONSTRAINT [PK_Certifications] PRIMARY KEY ([FirmId], [Type]),
        CONSTRAINT [FK_Certifications_Firms_FirmId] FOREIGN KEY ([FirmId]) REFERENCES [bidagg].[Firms] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[FirmCodes] (
        [FirmId] int NOT NULL,
        [System] nvarchar(20) NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        CONSTRAINT [PK_FirmCodes] PRIMARY KEY ([FirmId], [System], [Code]),
        CONSTRAINT [FK_FirmCodes_Firms_FirmId] FOREIGN KEY ([FirmId]) REFERENCES [bidagg].[Firms] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [PlanRoomId] int NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUsers_PlanRooms_PlanRoomId] FOREIGN KEY ([PlanRoomId]) REFERENCES [bidagg].[PlanRooms] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Invitations] (
        [Id] int NOT NULL IDENTITY,
        [ProjectId] int NOT NULL,
        [FirmId] int NOT NULL,
        [FirmName] nvarchar(200) NOT NULL,
        [Email] nvarchar(254) NOT NULL,
        [Certifications] nvarchar(100) NOT NULL,
        [CertCheckedOn] date NOT NULL,
        [SendClaimedAt] datetime2 NULL,
        [SendAttempts] int NOT NULL,
        [SendError] nvarchar(500) NULL,
        [SentAt] datetime2 NULL,
        [ReminderClaimedAt] datetime2 NULL,
        [RemindedAt] datetime2 NULL,
        [DeliveredAt] datetime2 NULL,
        [BouncedAt] datetime2 NULL,
        [OpenedAt] datetime2 NULL,
        [ShareWithSuppliers] bit NOT NULL,
        CONSTRAINT [PK_Invitations] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Invitations_Firms_FirmId] FOREIGN KEY ([FirmId]) REFERENCES [bidagg].[Firms] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Invitations_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [bidagg].[Projects] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[ProjectTrades] (
        [ProjectId] int NOT NULL,
        [TradesId] int NOT NULL,
        CONSTRAINT [PK_ProjectTrades] PRIMARY KEY ([ProjectId], [TradesId]),
        CONSTRAINT [FK_ProjectTrades_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [bidagg].[Projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ProjectTrades_Trades_TradesId] FOREIGN KEY ([TradesId]) REFERENCES [bidagg].[Trades] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[ReportOrders] (
        [Id] int NOT NULL IDENTITY,
        [PlanRoomId] int NOT NULL,
        [ProjectId] int NOT NULL,
        [ReportType] nvarchar(20) NOT NULL,
        [TradeId] int NULL,
        [Reference] nvarchar(100) NOT NULL,
        [Fee] decimal(9,2) NOT NULL,
        [OrderedAt] datetime2 NOT NULL,
        [OrderedBy] nvarchar(256) NOT NULL,
        [CancelledAt] datetime2 NULL,
        [DeliveredAt] datetime2 NULL,
        [EmailedAt] datetime2 NULL,
        [InvoiceNumber] int NULL,
        CONSTRAINT [PK_ReportOrders] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ReportOrders_Trade] CHECK (([ReportType] = 'SupplierList' AND [TradeId] IS NOT NULL) OR ([ReportType] <> 'SupplierList' AND [TradeId] IS NULL)),
        CONSTRAINT [FK_ReportOrders_PlanRooms_PlanRoomId] FOREIGN KEY ([PlanRoomId]) REFERENCES [bidagg].[PlanRooms] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReportOrders_Projects_ProjectId] FOREIGN KEY ([ProjectId]) REFERENCES [bidagg].[Projects] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReportOrders_Trades_TradeId] FOREIGN KEY ([TradeId]) REFERENCES [bidagg].[Trades] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[TradeCodes] (
        [System] nvarchar(20) NOT NULL,
        [Prefix] nvarchar(10) NOT NULL,
        [TradeId] int NOT NULL,
        CONSTRAINT [PK_TradeCodes] PRIMARY KEY ([System], [Prefix], [TradeId]),
        CONSTRAINT [FK_TradeCodes_Trades_TradeId] FOREIGN KEY ([TradeId]) REFERENCES [bidagg].[Trades] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [bidagg].[AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [bidagg].[AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [bidagg].[AspNetUsers] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[InvitationTrades] (
        [InvitationId] int NOT NULL,
        [TradeId] int NOT NULL,
        [Answer] nvarchar(20) NULL,
        [AnsweredAt] datetime2 NULL,
        CONSTRAINT [PK_InvitationTrades] PRIMARY KEY ([InvitationId], [TradeId]),
        CONSTRAINT [CK_InvitationTrades_Answer] CHECK (([Answer] IS NULL AND [AnsweredAt] IS NULL) OR ([Answer] IS NOT NULL AND [AnsweredAt] IS NOT NULL)),
        CONSTRAINT [FK_InvitationTrades_Invitations_InvitationId] FOREIGN KEY ([InvitationId]) REFERENCES [bidagg].[Invitations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_InvitationTrades_Trades_TradeId] FOREIGN KEY ([TradeId]) REFERENCES [bidagg].[Trades] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[Replies] (
        [Id] int NOT NULL IDENTITY,
        [InvitationId] int NOT NULL,
        [Source] nvarchar(20) NOT NULL,
        [ExternalId] nvarchar(100) NULL,
        [Body] nvarchar(4000) NOT NULL,
        [ReceivedAt] datetime2 NOT NULL,
        [AiResult] nvarchar(max) NULL,
        [NeedsReview] bit NOT NULL,
        [ReviewedBy] nvarchar(256) NULL,
        [ReviewedAt] datetime2 NULL,
        CONSTRAINT [PK_Replies] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Replies_Invitations_InvitationId] FOREIGN KEY ([InvitationId]) REFERENCES [bidagg].[Invitations] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE TABLE [bidagg].[ReportOrderFiles] (
        [OrderId] int NOT NULL,
        [ReportPdf] varbinary(max) NOT NULL,
        [ReportCsv] varbinary(max) NOT NULL,
        [InvoicePdf] varbinary(max) NOT NULL,
        CONSTRAINT [PK_ReportOrderFiles] PRIMARY KEY ([OrderId]),
        CONSTRAINT [FK_ReportOrderFiles_ReportOrders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [bidagg].[ReportOrders] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'ReportType', N'Amount') AND [object_id] = OBJECT_ID(N'[bidagg].[ReportPrices]'))
        SET IDENTITY_INSERT [bidagg].[ReportPrices] ON;
    EXEC(N'INSERT INTO [bidagg].[ReportPrices] ([ReportType], [Amount])
    VALUES (N''OutreachRecord'', 25.0),
    (N''SubList'', NULL),
    (N''SupplierList'', NULL)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'ReportType', N'Amount') AND [object_id] = OBJECT_ID(N'[bidagg].[ReportPrices]'))
        SET IDENTITY_INSERT [bidagg].[ReportPrices] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Division', N'Name') AND [object_id] = OBJECT_ID(N'[bidagg].[Trades]'))
        SET IDENTITY_INSERT [bidagg].[Trades] ON;
    EXEC(N'INSERT INTO [bidagg].[Trades] ([Id], [Division], [Name])
    VALUES (1, N''03'', N''Concrete''),
    (2, N''07'', N''Roofing''),
    (3, N''09'', N''Painting / striping''),
    (4, N''22'', N''Plumbing''),
    (5, N''23'', N''HVAC''),
    (6, N''26'', N''Electrical''),
    (7, N''31'', N''Earthwork / site preparation''),
    (8, N''32'', N''Asphalt paving''),
    (9, N''32'', N''Hydroseeding / landscaping'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Division', N'Name') AND [object_id] = OBJECT_ID(N'[bidagg].[Trades]'))
        SET IDENTITY_INSERT [bidagg].[Trades] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Prefix', N'System', N'TradeId') AND [object_id] = OBJECT_ID(N'[bidagg].[TradeCodes]'))
        SET IDENTITY_INSERT [bidagg].[TradeCodes] ON;
    EXEC(N'INSERT INTO [bidagg].[TradeCodes] ([Prefix], [System], [TradeId])
    VALUES (N''237310'', N''Naics'', 8),
    (N''238110'', N''Naics'', 1),
    (N''238160'', N''Naics'', 2),
    (N''238210'', N''Naics'', 6),
    (N''238220'', N''Naics'', 4),
    (N''238220'', N''Naics'', 5),
    (N''238320'', N''Naics'', 3),
    (N''238910'', N''Naics'', 7),
    (N''561730'', N''Naics'', 9)');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Prefix', N'System', N'TradeId') AND [object_id] = OBJECT_ID(N'[bidagg].[TradeCodes]'))
        SET IDENTITY_INSERT [bidagg].[TradeCodes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [bidagg].[AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [bidagg].[AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [bidagg].[AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUsers_PlanRoomId] ON [bidagg].[AspNetUsers] ([PlanRoomId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [bidagg].[AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_AuditEvents_ProjectId_At] ON [bidagg].[AuditEvents] ([ProjectId], [At]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_FirmCodes_System_Code] ON [bidagg].[FirmCodes] ([System], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Firms_CobidId] ON [bidagg].[Firms] ([CobidId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_Invitations_FirmId] ON [bidagg].[Invitations] ([FirmId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invitations_ProjectId_FirmId] ON [bidagg].[Invitations] ([ProjectId], [FirmId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_InvitationTrades_TradeId] ON [bidagg].[InvitationTrades] ([TradeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PlanRooms_Name] ON [bidagg].[PlanRooms] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_ProjectTrades_TradesId] ON [bidagg].[ProjectTrades] ([TradesId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Replies_ExternalId] ON [bidagg].[Replies] ([ExternalId]) WHERE [ExternalId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_Replies_InvitationId] ON [bidagg].[Replies] ([InvitationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Replies_ReceivedAt] ON [bidagg].[Replies] ([ReceivedAt]) WHERE [NeedsReview] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ReportOrders_InvoiceNumber] ON [bidagg].[ReportOrders] ([InvoiceNumber]) WHERE [InvoiceNumber] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_ReportOrders_ProjectId] ON [bidagg].[ReportOrders] ([ProjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_ReportOrders_TradeId] ON [bidagg].[ReportOrders] ([TradeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ReportOrders_Open] ON [bidagg].[ReportOrders] ([PlanRoomId], [ProjectId], [ReportType], [TradeId], [Reference]) WHERE [DeliveredAt] IS NULL AND [CancelledAt] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    CREATE INDEX [IX_TradeCodes_TradeId] ON [bidagg].[TradeCodes] ([TradeId]);
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    EXEC('CREATE TRIGGER [bidagg].[TR_AuditEvents_AppendOnly] ON [bidagg].[AuditEvents] INSTEAD OF UPDATE, DELETE AS
    BEGIN
        THROW 51000, ''Audit events can only be added.'', 1;
    END')
END;

IF NOT EXISTS (
    SELECT * FROM [bidagg].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220040502_Initial'
)
BEGIN
    INSERT INTO [bidagg].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261220040502_Initial', N'10.0.16');
END;

COMMIT;
GO

