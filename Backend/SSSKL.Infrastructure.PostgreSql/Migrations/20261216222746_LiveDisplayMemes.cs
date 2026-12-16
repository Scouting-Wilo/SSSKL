using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261216222746_LiveDisplayMemes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // LiveDisplayMeme is a new BlobStorageItem discriminator value: no schema change.
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
    }
}
