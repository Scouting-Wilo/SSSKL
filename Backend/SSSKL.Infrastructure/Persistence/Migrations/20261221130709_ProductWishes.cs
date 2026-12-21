using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221130709_ProductWishes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProductWish",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                CreatedById = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Status = table.Column<int>(type: "int", nullable: false),
                StatusChangedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductWish", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductWish_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProductWishVote",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProductWishId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductWishVote", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductWishVote_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductWishVote_ProductWish_ProductWishId",
                    column: x => x.ProductWishId,
                    principalTable: "ProductWish",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ProductWish_CreatedById",
            table: "ProductWish",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_ProductWish_Status_CreatedOn",
            table: "ProductWish",
            columns: new[] { "Status", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductWishVote_ProductWishId_UserId",
            table: "ProductWishVote",
            columns: new[] { "ProductWishId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProductWishVote_UserId",
            table: "ProductWishVote",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ProductWishVote");

        migrationBuilder.DropTable(
            name: "ProductWish");
    }
}
