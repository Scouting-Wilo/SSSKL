using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221125231_EventAnswersAndBringList : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Note",
            table: "EventResponse",
            type: "nvarchar(140)",
            maxLength: 140,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "EventBringItem",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                ClaimedById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                ClaimedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventBringItem", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventBringItem_AspNetUsers_ClaimedById",
                    column: x => x.ClaimedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_EventBringItem_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EventBringItem_ClaimedById",
            table: "EventBringItem",
            column: "ClaimedById");

        migrationBuilder.CreateIndex(
            name: "IX_EventBringItem_EventId_CreatedOn",
            table: "EventBringItem",
            columns: new[] { "EventId", "CreatedOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EventBringItem");

        migrationBuilder.DropColumn(
            name: "Note",
            table: "EventResponse");
    }
}
