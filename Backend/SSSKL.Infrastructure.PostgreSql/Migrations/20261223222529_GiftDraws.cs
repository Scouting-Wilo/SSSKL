using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261223222529_GiftDraws : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "GiftDraw",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                Budget = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                ExchangeOn = table.Column<DateOnly>(type: "date", nullable: true),
                CreatedById = table.Column<string>(type: "text", nullable: false),
                DrawnOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GiftDraw", x => x.Id);
                table.ForeignKey(
                    name: "FK_GiftDraw_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "GiftDrawParticipant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                GiftDrawId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Wishlist = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                RecipientId = table.Column<string>(type: "text", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GiftDrawParticipant", x => x.Id);
                table.ForeignKey(
                    name: "FK_GiftDrawParticipant_AspNetUsers_RecipientId",
                    column: x => x.RecipientId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_GiftDrawParticipant_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_GiftDrawParticipant_GiftDraw_GiftDrawId",
                    column: x => x.GiftDrawId,
                    principalTable: "GiftDraw",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_GiftDraw_CreatedById",
            table: "GiftDraw",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_GiftDraw_CreatedOn",
            table: "GiftDraw",
            column: "CreatedOn");

        migrationBuilder.CreateIndex(
            name: "IX_GiftDrawParticipant_GiftDrawId_UserId",
            table: "GiftDrawParticipant",
            columns: new[] { "GiftDrawId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_GiftDrawParticipant_RecipientId",
            table: "GiftDrawParticipant",
            column: "RecipientId");

        migrationBuilder.CreateIndex(
            name: "IX_GiftDrawParticipant_UserId",
            table: "GiftDrawParticipant",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "GiftDrawParticipant");

        migrationBuilder.DropTable(
            name: "GiftDraw");
    }
}
