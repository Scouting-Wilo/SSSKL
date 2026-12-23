using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223234126_InviteLinksAndBirthdays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BirthdayDay",
            table: "AspNetUsers",
            type: "int",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BirthdayMonth",
            table: "AspNetUsers",
            type: "int",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "InviteLink",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Code = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Note = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ExpiresOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                MaxUses = table.Column<int>(type: "int", nullable: true),
                UseCount = table.Column<int>(type: "int", nullable: false),
                RevokedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedById = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                CreatedByName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InviteLink", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_InviteLink_Code",
            table: "InviteLink",
            column: "Code",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "InviteLink");

        migrationBuilder.DropColumn(
            name: "BirthdayDay",
            table: "AspNetUsers");

        migrationBuilder.DropColumn(
            name: "BirthdayMonth",
            table: "AspNetUsers");
    }
}
