using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261223234142_InviteLinksAndBirthdays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "BirthdayDay",
            table: "AspNetUsers",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "BirthdayMonth",
            table: "AspNetUsers",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "InviteLink",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                Note = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                ExpiresOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                MaxUses = table.Column<int>(type: "integer", nullable: true),
                UseCount = table.Column<int>(type: "integer", nullable: false),
                RevokedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedById = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                CreatedByName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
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
