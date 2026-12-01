using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlcanceOne.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSystemRoleKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SystemRoleKey",
                table: "AspNetRoles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            // Backfill: base roles seeded before this migration have DisplayName equal to
            // their key (Scope 1 = Tenant, 2 = Vendor). Phase 0 exposes no custom roles,
            // so these names identify only seeded roles. The seeder also adopts any role
            // missed here by name on its next run.
            migrationBuilder.Sql(
                """
                UPDATE "AspNetRoles"
                SET "SystemRoleKey" = "DisplayName"
                WHERE ("Scope" = 1 AND "DisplayName" IN ('TenantOwner', 'StoreManager', 'Cashier'))
                   OR ("Scope" = 2 AND "DisplayName" = 'PlatformSuperAdmin');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoles_TenantId_SystemRoleKey",
                table: "AspNetRoles",
                columns: new[] { "TenantId", "SystemRoleKey" },
                unique: true,
                filter: "\"SystemRoleKey\" IS NOT NULL")
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetRoles_TenantId_SystemRoleKey",
                table: "AspNetRoles");

            migrationBuilder.DropColumn(
                name: "SystemRoleKey",
                table: "AspNetRoles");
        }
    }
}
