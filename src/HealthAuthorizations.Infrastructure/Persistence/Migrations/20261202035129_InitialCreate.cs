using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HealthAuthorizations.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "AuthorizationIds",
                minValue: 1L);

            migrationBuilder.CreateTable(
                name: "Intermediaries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DocumentNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Intermediaries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProviderTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ServiceTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceTypes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Policyholders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TaxId = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    IntermediaryId = table.Column<int>(type: "int", nullable: true),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Policyholders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Policyholders_Intermediaries_IntermediaryId",
                        column: x => x.IntermediaryId,
                        principalTable: "Intermediaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Providers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProviderTypeId = table.Column<int>(type: "int", nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Providers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Providers_ProviderTypes_ProviderTypeId",
                        column: x => x.ProviderTypeId,
                        principalTable: "ProviderTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CostSharingPolicies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ServiceTypeId = table.Column<int>(type: "int", nullable: true),
                    InsurerPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ValidFrom = table.Column<DateOnly>(type: "date", nullable: false),
                    ValidTo = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostSharingPolicies", x => x.Id);
                    table.CheckConstraint("CK_CostSharingPolicies_InsurerPercentage", "[InsurerPercentage] BETWEEN 0 AND 100");
                    table.CheckConstraint("CK_CostSharingPolicies_Validity", "[ValidTo] IS NULL OR [ValidTo] >= [ValidFrom]");
                    table.ForeignKey(
                        name: "FK_CostSharingPolicies_ServiceTypes_ServiceTypeId",
                        column: x => x.ServiceTypeId,
                        principalTable: "ServiceTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderTypeServiceTypes",
                columns: table => new
                {
                    ProviderTypeId = table.Column<int>(type: "int", nullable: false),
                    ServiceTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderTypeServiceTypes", x => new { x.ProviderTypeId, x.ServiceTypeId });
                    table.ForeignKey(
                        name: "FK_ProviderTypeServiceTypes_ProviderTypes_ProviderTypeId",
                        column: x => x.ProviderTypeId,
                        principalTable: "ProviderTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProviderTypeServiceTypes_ServiceTypes_ServiceTypeId",
                        column: x => x.ServiceTypeId,
                        principalTable: "ServiceTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Affiliates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AffiliateNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    DocumentNumber = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BirthDate = table.Column<DateOnly>(type: "date", nullable: false),
                    PolicyholderId = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Affiliates", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Affiliates_Policyholders_PolicyholderId",
                        column: x => x.PolicyholderId,
                        principalTable: "Policyholders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Authorizations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    Number = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    AffiliateId = table.Column<int>(type: "int", nullable: false),
                    ProviderId = table.Column<int>(type: "int", nullable: false),
                    PolicyholderId = table.Column<int>(type: "int", nullable: false),
                    IntermediaryId = table.Column<int>(type: "int", nullable: true),
                    AuthorizationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Diagnosis = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    DeactivationReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DeactivatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TotalClaimedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalInsurerAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAffiliateAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IdempotencyKey = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ModifiedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ModifiedBy = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Authorizations", x => x.Id);
                    table.CheckConstraint("CK_Authorizations_Amounts", "[TotalClaimedAmount] >= 0 AND [TotalInsurerAmount] >= 0 AND [TotalAffiliateAmount] >= 0 AND [TotalInsurerAmount] + [TotalAffiliateAmount] = [TotalClaimedAmount]");
                    table.CheckConstraint("CK_Authorizations_Deactivation", "[Status] <> 2 OR ([DeactivationReason] IS NOT NULL AND [DeactivatedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_Authorizations_Status", "[Status] IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_Authorizations_Affiliates_AffiliateId",
                        column: x => x.AffiliateId,
                        principalTable: "Affiliates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Authorizations_Intermediaries_IntermediaryId",
                        column: x => x.IntermediaryId,
                        principalTable: "Intermediaries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Authorizations_Policyholders_PolicyholderId",
                        column: x => x.PolicyholderId,
                        principalTable: "Policyholders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Authorizations_Providers_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "Providers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuthorizationDetails",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AuthorizationId = table.Column<long>(type: "bigint", nullable: false),
                    ServiceTypeId = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    ClaimedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    InsurerPercentage = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    InsurerAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AffiliateAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorizationDetails", x => x.Id);
                    table.CheckConstraint("CK_AuthorizationDetails_Amounts", "[ClaimedAmount] > 0 AND [InsurerAmount] >= 0 AND [AffiliateAmount] >= 0 AND [InsurerAmount] + [AffiliateAmount] = [ClaimedAmount]");
                    table.CheckConstraint("CK_AuthorizationDetails_InsurerPercentage", "[InsurerPercentage] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_AuthorizationDetails_Authorizations_AuthorizationId",
                        column: x => x.AuthorizationId,
                        principalTable: "Authorizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AuthorizationDetails_ServiceTypes_ServiceTypeId",
                        column: x => x.ServiceTypeId,
                        principalTable: "ServiceTypes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "CostSharingPolicies",
                columns: new[] { "Id", "InsurerPercentage", "ServiceTypeId", "ValidFrom", "ValidTo" },
                values: new object[] { 1, 70m, null, new DateOnly(2020, 1, 1), null });

            migrationBuilder.InsertData(
                table: "Intermediaries",
                columns: new[] { "Id", "Code", "DocumentNumber", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, "INT-001", "130000001", true, "Corredores del Caribe" },
                    { 2, "INT-002", "130000002", true, "Asesores Médicos Asociados" },
                    { 3, "INT-003", "130000003", true, "Corredora Nacional de Seguros" }
                });

            migrationBuilder.InsertData(
                table: "Policyholders",
                columns: new[] { "Id", "Code", "IntermediaryId", "IsActive", "Name", "TaxId" },
                values: new object[] { 5, "POL-005", null, true, "Cliente Directo SRL", "101000005" });

            migrationBuilder.InsertData(
                table: "ProviderTypes",
                columns: new[] { "Id", "Code", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, "PHY", true, "Médico" },
                    { 2, "PHA", true, "Farmacia" },
                    { 3, "CLI", true, "Clínica" },
                    { 4, "LAB", true, "Laboratorio" }
                });

            migrationBuilder.InsertData(
                table: "ServiceTypes",
                columns: new[] { "Id", "Code", "IsActive", "Name" },
                values: new object[,]
                {
                    { 1, "CONS", true, "Consulta" },
                    { 2, "EMER", true, "Emergencia" },
                    { 3, "HOSP", true, "Hospitalización" },
                    { 4, "LAB", true, "Laboratorio" },
                    { 5, "IMG", true, "Imágenes" },
                    { 6, "MED", true, "Medicamentos" }
                });

            migrationBuilder.InsertData(
                table: "Affiliates",
                columns: new[] { "Id", "AffiliateNumber", "BirthDate", "DocumentNumber", "FirstName", "IsActive", "LastName", "PolicyholderId" },
                values: new object[,]
                {
                    { 5, "AF-000005", new DateOnly(1970, 6, 6), "40200000005", "Rosa", true, "Gómez", 5 },
                    { 10, "AF-000010", new DateOnly(1980, 11, 11), "40200000010", "Miguel", true, "Ramírez", 5 },
                    { 15, "AF-000015", new DateOnly(1990, 4, 16), "40200000015", "Lucía", true, "Santana", 5 },
                    { 20, "AF-000020", new DateOnly(2000, 9, 21), "40200000020", "Ramón", false, "Batista", 5 }
                });

            migrationBuilder.InsertData(
                table: "Policyholders",
                columns: new[] { "Id", "Code", "IntermediaryId", "IsActive", "Name", "TaxId" },
                values: new object[,]
                {
                    { 1, "POL-001", 1, true, "Constructora Horizonte SRL", "101000001" },
                    { 2, "POL-002", 1, true, "Alimentos del Valle SA", "101000002" },
                    { 3, "POL-003", 2, true, "Tecnologías Integradas SRL", "101000003" },
                    { 4, "POL-004", 3, true, "Colegio San Martín", "101000004" }
                });

            migrationBuilder.InsertData(
                table: "ProviderTypeServiceTypes",
                columns: new[] { "ProviderTypeId", "ServiceTypeId" },
                values: new object[,]
                {
                    { 1, 1 },
                    { 2, 6 },
                    { 3, 1 },
                    { 3, 2 },
                    { 3, 3 },
                    { 3, 4 },
                    { 3, 5 },
                    { 4, 4 },
                    { 4, 5 }
                });

            migrationBuilder.InsertData(
                table: "Providers",
                columns: new[] { "Id", "Code", "IsActive", "Name", "ProviderTypeId" },
                values: new object[,]
                {
                    { 1, "PRV-001", true, "Dr. Juan Martínez", 1 },
                    { 2, "PRV-002", true, "Dra. Carmen Reyes", 1 },
                    { 3, "PRV-003", true, "Farmacia Central", 2 },
                    { 4, "PRV-004", true, "Farmacia La Salud", 2 },
                    { 5, "PRV-005", true, "Clínica Santa Lucía", 3 },
                    { 6, "PRV-006", true, "Centro Médico del Este", 3 },
                    { 7, "PRV-007", true, "Hospital Metropolitano", 3 },
                    { 8, "PRV-008", true, "Laboratorio Clínico Referencia", 4 },
                    { 9, "PRV-009", true, "Laboratorio Diagnóstico Integral", 4 },
                    { 10, "PRV-010", false, "Clínica Cerrada (inactiva)", 3 }
                });

            migrationBuilder.InsertData(
                table: "Affiliates",
                columns: new[] { "Id", "AffiliateNumber", "BirthDate", "DocumentNumber", "FirstName", "IsActive", "LastName", "PolicyholderId" },
                values: new object[,]
                {
                    { 1, "AF-000001", new DateOnly(1962, 2, 2), "40200000001", "Ana", true, "Pérez", 1 },
                    { 2, "AF-000002", new DateOnly(1964, 3, 3), "40200000002", "Luis", true, "García", 2 },
                    { 3, "AF-000003", new DateOnly(1966, 4, 4), "40200000003", "María", true, "Rodríguez", 3 },
                    { 4, "AF-000004", new DateOnly(1968, 5, 5), "40200000004", "Carlos", true, "Martínez", 4 },
                    { 6, "AF-000006", new DateOnly(1972, 7, 7), "40200000006", "José", true, "Díaz", 1 },
                    { 7, "AF-000007", new DateOnly(1974, 8, 8), "40200000007", "Laura", true, "Hernández", 2 },
                    { 8, "AF-000008", new DateOnly(1976, 9, 9), "40200000008", "Pedro", true, "Jiménez", 3 },
                    { 9, "AF-000009", new DateOnly(1978, 10, 10), "40200000009", "Carmen", true, "Torres", 4 },
                    { 11, "AF-000011", new DateOnly(1982, 12, 12), "40200000011", "Elena", true, "Castillo", 1 },
                    { 12, "AF-000012", new DateOnly(1984, 1, 13), "40200000012", "Jorge", true, "Morales", 2 },
                    { 13, "AF-000013", new DateOnly(1986, 2, 14), "40200000013", "Isabel", true, "Reyes", 3 },
                    { 14, "AF-000014", new DateOnly(1988, 3, 15), "40200000014", "Rafael", true, "Vargas", 4 },
                    { 16, "AF-000016", new DateOnly(1992, 5, 17), "40200000016", "Andrés", true, "Rosario", 1 },
                    { 17, "AF-000017", new DateOnly(1994, 6, 18), "40200000017", "Patricia", true, "Medina", 2 },
                    { 18, "AF-000018", new DateOnly(1996, 7, 19), "40200000018", "Fernando", true, "Guzmán", 3 },
                    { 19, "AF-000019", new DateOnly(1998, 8, 20), "40200000019", "Sofía", true, "Peña", 4 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Affiliates_AffiliateNumber",
                table: "Affiliates",
                column: "AffiliateNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Affiliates_DocumentNumber",
                table: "Affiliates",
                column: "DocumentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Affiliates_PolicyholderId",
                table: "Affiliates",
                column: "PolicyholderId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthorizationDetails_AuthorizationId",
                table: "AuthorizationDetails",
                column: "AuthorizationId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthorizationDetails_ServiceTypeId",
                table: "AuthorizationDetails",
                column: "ServiceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_AffiliateId_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "AffiliateId", "AuthorizationDate", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "AuthorizationDate", "Id" },
                descending: new bool[0])
                .Annotation("SqlServer:Include", new[] { "Number", "AffiliateId", "ProviderId", "PolicyholderId", "Status", "TotalClaimedAmount", "TotalInsurerAmount", "TotalAffiliateAmount" });

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_IdempotencyKey",
                table: "Authorizations",
                column: "IdempotencyKey",
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_IntermediaryId_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "IntermediaryId", "AuthorizationDate", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_Number",
                table: "Authorizations",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_PolicyholderId_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "PolicyholderId", "AuthorizationDate", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_ProviderId_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "ProviderId", "AuthorizationDate", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_Authorizations_Status_AuthorizationDate_Id",
                table: "Authorizations",
                columns: new[] { "Status", "AuthorizationDate", "Id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "IX_CostSharingPolicies_ServiceTypeId_ValidFrom",
                table: "CostSharingPolicies",
                columns: new[] { "ServiceTypeId", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_Intermediaries_Code",
                table: "Intermediaries",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Intermediaries_DocumentNumber",
                table: "Intermediaries",
                column: "DocumentNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Policyholders_Code",
                table: "Policyholders",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Policyholders_IntermediaryId",
                table: "Policyholders",
                column: "IntermediaryId");

            migrationBuilder.CreateIndex(
                name: "IX_Policyholders_TaxId",
                table: "Policyholders",
                column: "TaxId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Providers_Code",
                table: "Providers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Providers_ProviderTypeId",
                table: "Providers",
                column: "ProviderTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ProviderTypes_Code",
                table: "ProviderTypes",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderTypeServiceTypes_ServiceTypeId",
                table: "ProviderTypeServiceTypes",
                column: "ServiceTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_ServiceTypes_Code",
                table: "ServiceTypes",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuthorizationDetails");

            migrationBuilder.DropTable(
                name: "CostSharingPolicies");

            migrationBuilder.DropTable(
                name: "ProviderTypeServiceTypes");

            migrationBuilder.DropTable(
                name: "Authorizations");

            migrationBuilder.DropTable(
                name: "ServiceTypes");

            migrationBuilder.DropTable(
                name: "Affiliates");

            migrationBuilder.DropTable(
                name: "Providers");

            migrationBuilder.DropTable(
                name: "Policyholders");

            migrationBuilder.DropTable(
                name: "ProviderTypes");

            migrationBuilder.DropTable(
                name: "Intermediaries");

            migrationBuilder.DropSequence(
                name: "AuthorizationIds");
        }
    }
}
