using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216215708_QueryIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_UserStats_Id",
            table: "UserStats");

        migrationBuilder.DropIndex(
            name: "IX_TopUp_UserId",
            table: "TopUp");

        migrationBuilder.DropIndex(
            name: "IX_Reaction_Id",
            table: "Reaction");

        migrationBuilder.DropIndex(
            name: "IX_QuoteVote_Id",
            table: "QuoteVote");

        migrationBuilder.DropIndex(
            name: "IX_QuoteAuthor_Id",
            table: "QuoteAuthor");

        migrationBuilder.DropIndex(
            name: "IX_PushSubscription_Id",
            table: "PushSubscription");

        migrationBuilder.DropIndex(
            name: "IX_Notification_Id",
            table: "Notification");

        migrationBuilder.DropIndex(
            name: "IX_AchievementEntry_Id",
            table: "AchievementEntry");

        migrationBuilder.CreateIndex(
            name: "IX_TopUp_CreatedOn",
            table: "TopUp",
            column: "CreatedOn");

        migrationBuilder.CreateIndex(
            name: "IX_TopUp_UserId_CreatedOn",
            table: "TopUp",
            columns: new[] { "UserId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Order_CreatedOn",
            table: "Order",
            column: "CreatedOn");

        migrationBuilder.CreateIndex(
            name: "IX_Notification_UserId_CreatedOn",
            table: "Notification",
            columns: new[] { "UserId", "CreatedOn" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_TopUp_CreatedOn",
            table: "TopUp");

        migrationBuilder.DropIndex(
            name: "IX_TopUp_UserId_CreatedOn",
            table: "TopUp");

        migrationBuilder.DropIndex(
            name: "IX_Order_CreatedOn",
            table: "Order");

        migrationBuilder.DropIndex(
            name: "IX_Notification_UserId_CreatedOn",
            table: "Notification");

        migrationBuilder.CreateIndex(
            name: "IX_UserStats_Id",
            table: "UserStats",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_TopUp_UserId",
            table: "TopUp",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Reaction_Id",
            table: "Reaction",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteVote_Id",
            table: "QuoteVote",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteAuthor_Id",
            table: "QuoteAuthor",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscription_Id",
            table: "PushSubscription",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notification_Id",
            table: "Notification",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AchievementEntry_Id",
            table: "AchievementEntry",
            column: "Id",
            unique: true);
    }
}
