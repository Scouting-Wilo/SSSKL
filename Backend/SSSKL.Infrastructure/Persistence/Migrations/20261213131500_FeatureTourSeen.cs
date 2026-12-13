using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class FeatureTourSeen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Null for everyone: every member sees the "Ontdek SSSKL" page once after this deploy.
            migrationBuilder.AddColumn<DateTime>(
                name: "FeatureTourSeenOn",
                table: "AspNetUsers",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FeatureTourSeenOn",
                table: "AspNetUsers");
        }
    }
}
