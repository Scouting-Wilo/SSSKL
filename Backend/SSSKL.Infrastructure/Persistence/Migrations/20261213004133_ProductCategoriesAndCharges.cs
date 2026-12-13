using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261213004133_ProductCategoriesAndCharges : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Description",
            table: "TopUp",
            type: "nvarchar(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "CategoryId",
            table: "Product",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ImageId",
            table: "Product",
            type: "uniqueidentifier",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "ProductCategory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                SortOrder = table.Column<int>(type: "int", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductCategory", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Product_CategoryId",
            table: "Product",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Product_ImageId",
            table: "Product",
            column: "ImageId");

        migrationBuilder.CreateIndex(
            name: "IX_ProductCategory_Name",
            table: "ProductCategory",
            column: "Name",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_Product_BlobStorageItem_ImageId",
            table: "Product",
            column: "ImageId",
            principalTable: "BlobStorageItem",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);

        migrationBuilder.AddForeignKey(
            name: "FK_Product_ProductCategory_CategoryId",
            table: "Product",
            column: "CategoryId",
            principalTable: "ProductCategory",
            principalColumn: "Id",
            onDelete: ReferentialAction.SetNull);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Product_BlobStorageItem_ImageId",
            table: "Product");

        migrationBuilder.DropForeignKey(
            name: "FK_Product_ProductCategory_CategoryId",
            table: "Product");

        migrationBuilder.DropTable(
            name: "ProductCategory");

        migrationBuilder.DropIndex(
            name: "IX_Product_CategoryId",
            table: "Product");

        migrationBuilder.DropIndex(
            name: "IX_Product_ImageId",
            table: "Product");

        migrationBuilder.DropColumn(
            name: "Description",
            table: "TopUp");

        migrationBuilder.DropColumn(
            name: "CategoryId",
            table: "Product");

        migrationBuilder.DropColumn(
            name: "ImageId",
            table: "Product");
    }
}
