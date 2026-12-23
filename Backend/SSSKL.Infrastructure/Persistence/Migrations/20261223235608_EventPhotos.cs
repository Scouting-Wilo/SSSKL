using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261223235608_EventPhotos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EventPhoto",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UploadedById = table.Column<string>(type: "nvarchar(450)", nullable: false),
                FileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ThumbnailFileName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPhoto", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventPhoto_AspNetUsers_UploadedById",
                    column: x => x.UploadedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventPhoto_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EventPhoto_CreatedOn",
            table: "EventPhoto",
            column: "CreatedOn");

        migrationBuilder.CreateIndex(
            name: "IX_EventPhoto_EventId_CreatedOn",
            table: "EventPhoto",
            columns: new[] { "EventId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_EventPhoto_UploadedById",
            table: "EventPhoto",
            column: "UploadedById");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EventPhoto");
    }
}
