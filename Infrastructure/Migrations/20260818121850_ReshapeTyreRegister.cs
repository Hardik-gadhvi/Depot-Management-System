using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ReshapeTyreRegister : Migration
    {
        /// <summary>
        /// Reshapes the tyre tables, which have never held a row: the entities and
        /// the original migration were written, and no code was ever built on top
        /// of them. So this is a redefinition, not a data migration, and nothing
        /// here attempts to carry old values forward.
        ///
        /// The scaffolder offered to rename <c>VehicleId</c> to <c>TyreId</c>
        /// because both are uuid columns. That is replaced below with an explicit
        /// drop and add: same shape, completely different meaning, and a rename
        /// would relabel vehicle ids as tyre ids without a word.
        ///
        /// If the assumption above is wrong and rows do exist, this fails loudly on
        /// the new foreign keys — <c>DepotId</c> and <c>TyreId</c> default to the
        /// empty Guid, which matches no depot and no tyre. That is the right
        /// direction to fail in.
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TyreInstallations_Tyres_NewTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_TyreInstallations_Tyres_OldTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_NewTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_OldTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "NewTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "OldTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "VehicleId",
                table: "TyreInstallations");

            migrationBuilder.AddColumn<Guid>(
                name: "TyreId",
                table: "TyreInstallations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.RenameColumn(
                name: "InstallationDate",
                table: "TyreInstallations",
                newName: "InstalledAt");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Tyres",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<Guid>(
                name: "DepotId",
                table: "Tyres",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Tyres",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Position",
                table: "TyreInstallations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "RemovedAt",
                table: "TyreInstallations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReplacedTyreId",
                table: "TyreInstallations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleRegistration",
                table: "TyreInstallations",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Tyres_DepotId_Status",
                table: "Tyres",
                columns: new[] { "DepotId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_ReplacedTyreId",
                table: "TyreInstallations",
                column: "ReplacedTyreId");

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_TyreId",
                table: "TyreInstallations",
                column: "TyreId",
                unique: true,
                filter: "\"RemovedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_VehicleRegistration",
                table: "TyreInstallations",
                column: "VehicleRegistration");

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_VehicleRegistration_Position",
                table: "TyreInstallations",
                columns: new[] { "VehicleRegistration", "Position" },
                unique: true,
                filter: "\"RemovedAt\" IS NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_TyreInstallations_Tyres_ReplacedTyreId",
                table: "TyreInstallations",
                column: "ReplacedTyreId",
                principalTable: "Tyres",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TyreInstallations_Tyres_TyreId",
                table: "TyreInstallations",
                column: "TyreId",
                principalTable: "Tyres",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Tyres_Depots_DepotId",
                table: "Tyres",
                column: "DepotId",
                principalTable: "Depots",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TyreInstallations_Tyres_ReplacedTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_TyreInstallations_Tyres_TyreId",
                table: "TyreInstallations");

            migrationBuilder.DropForeignKey(
                name: "FK_Tyres_Depots_DepotId",
                table: "Tyres");

            migrationBuilder.DropIndex(
                name: "IX_Tyres_DepotId_Status",
                table: "Tyres");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_ReplacedTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_TyreId",
                table: "TyreInstallations");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_VehicleRegistration",
                table: "TyreInstallations");

            migrationBuilder.DropIndex(
                name: "IX_TyreInstallations_VehicleRegistration_Position",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "DepotId",
                table: "Tyres");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Tyres");

            migrationBuilder.DropColumn(
                name: "Position",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "RemovedAt",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "ReplacedTyreId",
                table: "TyreInstallations");

            migrationBuilder.DropColumn(
                name: "VehicleRegistration",
                table: "TyreInstallations");

            migrationBuilder.RenameColumn(
                name: "TyreId",
                table: "TyreInstallations",
                newName: "VehicleId");

            migrationBuilder.RenameColumn(
                name: "InstalledAt",
                table: "TyreInstallations",
                newName: "InstallationDate");

            migrationBuilder.AlterColumn<string>(
                name: "Category",
                table: "Tyres",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AddColumn<Guid>(
                name: "NewTyreId",
                table: "TyreInstallations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "OldTyreId",
                table: "TyreInstallations",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_NewTyreId",
                table: "TyreInstallations",
                column: "NewTyreId");

            migrationBuilder.CreateIndex(
                name: "IX_TyreInstallations_OldTyreId",
                table: "TyreInstallations",
                column: "OldTyreId");

            migrationBuilder.AddForeignKey(
                name: "FK_TyreInstallations_Tyres_NewTyreId",
                table: "TyreInstallations",
                column: "NewTyreId",
                principalTable: "Tyres",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TyreInstallations_Tyres_OldTyreId",
                table: "TyreInstallations",
                column: "OldTyreId",
                principalTable: "Tyres",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
