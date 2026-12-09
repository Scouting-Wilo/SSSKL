using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderCorrectionsAndRequestKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderCorrection",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Amount = table.Column<int>(type: "int", nullable: false),
                    Paid = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    OrderCreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    HandledById = table.Column<string>(type: "nvarchar(450)", nullable: true),
                    HandledOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderCorrection", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderCorrection_AspNetUsers_HandledById",
                        column: x => x.HandledById,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrderCorrection_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderCorrection_Order_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Order",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrderRequestKey",
                columns: table => new
                {
                    Key = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Result = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRequestKey", x => x.Key);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderCorrection_HandledById",
                table: "OrderCorrection",
                column: "HandledById");

            migrationBuilder.CreateIndex(
                name: "IX_OrderCorrection_OrderId",
                table: "OrderCorrection",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderCorrection_Status_CreatedOn",
                table: "OrderCorrection",
                columns: new[] { "Status", "CreatedOn" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderCorrection_UserId",
                table: "OrderCorrection",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestKey_CreatedOn",
                table: "OrderRequestKey",
                column: "CreatedOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderCorrection");

            migrationBuilder.DropTable(
                name: "OrderRequestKey");
        }
    }
}
