using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class SaldoTransfers : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SaldoTransfer",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SenderId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                RecipientId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                Message = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                RequestKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SaldoTransfer", x => x.Id);
                table.ForeignKey(
                    name: "FK_SaldoTransfer_AspNetUsers_RecipientId",
                    column: x => x.RecipientId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SaldoTransfer_AspNetUsers_SenderId",
                    column: x => x.SenderId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_RecipientId_CreatedOn",
            table: "SaldoTransfer",
            columns: new[] { "RecipientId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_RequestKey",
            table: "SaldoTransfer",
            column: "RequestKey",
            unique: true,
            filter: "[RequestKey] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_SenderId_CreatedOn",
            table: "SaldoTransfer",
            columns: new[] { "SenderId", "CreatedOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SaldoTransfer");
    }
}
