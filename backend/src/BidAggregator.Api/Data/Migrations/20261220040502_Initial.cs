using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BidAggregator.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "bidagg");

            migrationBuilder.CreateSequence<int>(
                name: "InvoiceNumbers",
                schema: "bidagg",
                startValue: 1001L);

            migrationBuilder.CreateTable(
                name: "AuditEvents",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    At = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    ProjectId = table.Column<int>(type: "int", nullable: true),
                    InvitationId = table.Column<int>(type: "int", nullable: true),
                    FirmId = table.Column<int>(type: "int", nullable: true),
                    Detail = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Firms",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CobidId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    LegalName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    Phone = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    County = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    EmailOverride = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    PhoneOverride = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OptedOutAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PreferredTradeIds = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreferredCounties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastImportedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Firms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlanRooms",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ContactName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    BillingAddress = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlanRooms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Projects",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Owner = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    County = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    BidAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FundingProgram = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    GoalPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: true),
                    EstimateBracket = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    PlansUrl = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ResponseDeadline = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OutreachStartedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Projects", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReportPrices",
                schema: "bidagg",
                columns: table => new
                {
                    ReportType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportPrices", x => x.ReportType);
                });

            migrationBuilder.CreateTable(
                name: "Trades",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Division = table.Column<string>(type: "nchar(2)", fixedLength: true, maxLength: 2, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trades", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Certifications",
                schema: "bidagg",
                columns: table => new
                {
                    FirmId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false),
                    LastCheckedOn = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Certifications", x => new { x.FirmId, x.Type });
                    table.ForeignKey(
                        name: "FK_Certifications_Firms_FirmId",
                        column: x => x.FirmId,
                        principalSchema: "bidagg",
                        principalTable: "Firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FirmCodes",
                schema: "bidagg",
                columns: table => new
                {
                    FirmId = table.Column<int>(type: "int", nullable: false),
                    System = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FirmCodes", x => new { x.FirmId, x.System, x.Code });
                    table.ForeignKey(
                        name: "FK_FirmCodes_Firms_FirmId",
                        column: x => x.FirmId,
                        principalSchema: "bidagg",
                        principalTable: "Firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    PlanRoomId = table.Column<int>(type: "int", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUsers_PlanRooms_PlanRoomId",
                        column: x => x.PlanRoomId,
                        principalSchema: "bidagg",
                        principalTable: "PlanRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Invitations",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProjectId = table.Column<int>(type: "int", nullable: false),
                    FirmId = table.Column<int>(type: "int", nullable: false),
                    FirmName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Certifications = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    CertCheckedOn = table.Column<DateOnly>(type: "date", nullable: false),
                    SendClaimedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SendAttempts = table.Column<int>(type: "int", nullable: false),
                    SendError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReminderClaimedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RemindedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeliveredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    BouncedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    OpenedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ShareWithSuppliers = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Invitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Invitations_Firms_FirmId",
                        column: x => x.FirmId,
                        principalSchema: "bidagg",
                        principalTable: "Firms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Invitations_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "bidagg",
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProjectTrades",
                schema: "bidagg",
                columns: table => new
                {
                    ProjectId = table.Column<int>(type: "int", nullable: false),
                    TradesId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectTrades", x => new { x.ProjectId, x.TradesId });
                    table.ForeignKey(
                        name: "FK_ProjectTrades_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "bidagg",
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProjectTrades_Trades_TradesId",
                        column: x => x.TradesId,
                        principalSchema: "bidagg",
                        principalTable: "Trades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportOrders",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlanRoomId = table.Column<int>(type: "int", nullable: false),
                    ProjectId = table.Column<int>(type: "int", nullable: false),
                    ReportType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    TradeId = table.Column<int>(type: "int", nullable: true),
                    Reference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Fee = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    OrderedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OrderedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeliveredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EmailedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InvoiceNumber = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportOrders", x => x.Id);
                    table.CheckConstraint("CK_ReportOrders_Trade", "([ReportType] = 'SupplierList' AND [TradeId] IS NOT NULL) OR ([ReportType] <> 'SupplierList' AND [TradeId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_ReportOrders_PlanRooms_PlanRoomId",
                        column: x => x.PlanRoomId,
                        principalSchema: "bidagg",
                        principalTable: "PlanRooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportOrders_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "bidagg",
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportOrders_Trades_TradeId",
                        column: x => x.TradeId,
                        principalSchema: "bidagg",
                        principalTable: "Trades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TradeCodes",
                schema: "bidagg",
                columns: table => new
                {
                    System = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Prefix = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    TradeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeCodes", x => new { x.System, x.Prefix, x.TradeId });
                    table.ForeignKey(
                        name: "FK_TradeCodes_Trades_TradeId",
                        column: x => x.TradeId,
                        principalSchema: "bidagg",
                        principalTable: "Trades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "bidagg",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "bidagg",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "bidagg",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "bidagg",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "bidagg",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvitationTrades",
                schema: "bidagg",
                columns: table => new
                {
                    InvitationId = table.Column<int>(type: "int", nullable: false),
                    TradeId = table.Column<int>(type: "int", nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    AnsweredAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvitationTrades", x => new { x.InvitationId, x.TradeId });
                    table.CheckConstraint("CK_InvitationTrades_Answer", "([Answer] IS NULL AND [AnsweredAt] IS NULL) OR ([Answer] IS NOT NULL AND [AnsweredAt] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InvitationTrades_Invitations_InvitationId",
                        column: x => x.InvitationId,
                        principalSchema: "bidagg",
                        principalTable: "Invitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InvitationTrades_Trades_TradeId",
                        column: x => x.TradeId,
                        principalSchema: "bidagg",
                        principalTable: "Trades",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Replies",
                schema: "bidagg",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InvitationId = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AiResult = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    NeedsReview = table.Column<bool>(type: "bit", nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Replies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Replies_Invitations_InvitationId",
                        column: x => x.InvitationId,
                        principalSchema: "bidagg",
                        principalTable: "Invitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportOrderFiles",
                schema: "bidagg",
                columns: table => new
                {
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    ReportPdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ReportCsv = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    InvoicePdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportOrderFiles", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_ReportOrderFiles_ReportOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "bidagg",
                        principalTable: "ReportOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "bidagg",
                table: "ReportPrices",
                columns: new[] { "ReportType", "Amount" },
                values: new object[,]
                {
                    { "OutreachRecord", 25m },
                    { "SubList", null },
                    { "SupplierList", null }
                });

            migrationBuilder.InsertData(
                schema: "bidagg",
                table: "Trades",
                columns: new[] { "Id", "Division", "Name" },
                values: new object[,]
                {
                    { 1, "03", "Concrete" },
                    { 2, "07", "Roofing" },
                    { 3, "09", "Painting / striping" },
                    { 4, "22", "Plumbing" },
                    { 5, "23", "HVAC" },
                    { 6, "26", "Electrical" },
                    { 7, "31", "Earthwork / site preparation" },
                    { 8, "32", "Asphalt paving" },
                    { 9, "32", "Hydroseeding / landscaping" }
                });

            migrationBuilder.InsertData(
                schema: "bidagg",
                table: "TradeCodes",
                columns: new[] { "Prefix", "System", "TradeId" },
                values: new object[,]
                {
                    { "237310", "Naics", 8 },
                    { "238110", "Naics", 1 },
                    { "238160", "Naics", 2 },
                    { "238210", "Naics", 6 },
                    { "238220", "Naics", 4 },
                    { "238220", "Naics", 5 },
                    { "238320", "Naics", 3 },
                    { "238910", "Naics", 7 },
                    { "561730", "Naics", 9 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "bidagg",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "bidagg",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "bidagg",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_PlanRoomId",
                schema: "bidagg",
                table: "AspNetUsers",
                column: "PlanRoomId");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "bidagg",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true,
                filter: "[NormalizedUserName] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_ProjectId_At",
                schema: "bidagg",
                table: "AuditEvents",
                columns: new[] { "ProjectId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_FirmCodes_System_Code",
                schema: "bidagg",
                table: "FirmCodes",
                columns: new[] { "System", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_Firms_CobidId",
                schema: "bidagg",
                table: "Firms",
                column: "CobidId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invitations_FirmId",
                schema: "bidagg",
                table: "Invitations",
                column: "FirmId");

            migrationBuilder.CreateIndex(
                name: "IX_Invitations_ProjectId_FirmId",
                schema: "bidagg",
                table: "Invitations",
                columns: new[] { "ProjectId", "FirmId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InvitationTrades_TradeId",
                schema: "bidagg",
                table: "InvitationTrades",
                column: "TradeId");

            migrationBuilder.CreateIndex(
                name: "IX_PlanRooms_Name",
                schema: "bidagg",
                table: "PlanRooms",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProjectTrades_TradesId",
                schema: "bidagg",
                table: "ProjectTrades",
                column: "TradesId");

            migrationBuilder.CreateIndex(
                name: "IX_Replies_ExternalId",
                schema: "bidagg",
                table: "Replies",
                column: "ExternalId",
                unique: true,
                filter: "[ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Replies_InvitationId",
                schema: "bidagg",
                table: "Replies",
                column: "InvitationId");

            migrationBuilder.CreateIndex(
                name: "IX_Replies_ReceivedAt",
                schema: "bidagg",
                table: "Replies",
                column: "ReceivedAt",
                filter: "[NeedsReview] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_ReportOrders_InvoiceNumber",
                schema: "bidagg",
                table: "ReportOrders",
                column: "InvoiceNumber",
                unique: true,
                filter: "[InvoiceNumber] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReportOrders_ProjectId",
                schema: "bidagg",
                table: "ReportOrders",
                column: "ProjectId");

            migrationBuilder.CreateIndex(
                name: "IX_ReportOrders_TradeId",
                schema: "bidagg",
                table: "ReportOrders",
                column: "TradeId");

            migrationBuilder.CreateIndex(
                name: "UX_ReportOrders_Open",
                schema: "bidagg",
                table: "ReportOrders",
                columns: new[] { "PlanRoomId", "ProjectId", "ReportType", "TradeId", "Reference" },
                unique: true,
                filter: "[DeliveredAt] IS NULL AND [CancelledAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TradeCodes_TradeId",
                schema: "bidagg",
                table: "TradeCodes",
                column: "TradeId");

            // Added by hand: outreach history can be added to but never changed or deleted.
            migrationBuilder.Sql("""
                EXEC('CREATE TRIGGER [bidagg].[TR_AuditEvents_AppendOnly] ON [bidagg].[AuditEvents] INSTEAD OF UPDATE, DELETE AS
                BEGIN
                    THROW 51000, ''Audit events can only be added.'', 1;
                END')
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetUserClaims",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "AuditEvents",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Certifications",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "FirmCodes",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "InvitationTrades",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "ProjectTrades",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Replies",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "ReportOrderFiles",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "ReportPrices",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "TradeCodes",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "AspNetUsers",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Invitations",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "ReportOrders",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Firms",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "PlanRooms",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Projects",
                schema: "bidagg");

            migrationBuilder.DropTable(
                name: "Trades",
                schema: "bidagg");

            migrationBuilder.DropSequence(
                name: "InvoiceNumbers",
                schema: "bidagg");
        }
    }
}
