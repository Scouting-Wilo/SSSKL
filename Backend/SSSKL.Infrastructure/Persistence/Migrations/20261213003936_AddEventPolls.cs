using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SSSKL.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEventPolls : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "EventPoll",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreatorId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Deadline = table.Column<DateTime>(type: "datetime2", nullable: true),
                ClosedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                ChosenOptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                ReminderSentOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPoll", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventPoll_AspNetUsers_CreatorId",
                    column: x => x.CreatorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_EventPoll_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "EventPollOption",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                PollId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StartDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndDateTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPollOption", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventPollOption_EventPoll_PollId",
                    column: x => x.PollId,
                    principalTable: "EventPoll",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventPollRequiredRoles",
            columns: table => new
            {
                PollId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoleId = table.Column<string>(type: "nvarchar(450)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPollRequiredRoles", x => new { x.PollId, x.RoleId });
                table.ForeignKey(
                    name: "FK_EventPollRequiredRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventPollRequiredRoles_EventPoll_PollId",
                    column: x => x.PollId,
                    principalTable: "EventPoll",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventPollVote",
            columns: table => new
            {
                OptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Answer = table.Column<int>(type: "int", nullable: false),
                UpdatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventPollVote", x => new { x.OptionId, x.UserId });
                table.ForeignKey(
                    name: "FK_EventPollVote_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventPollVote_EventPollOption_OptionId",
                    column: x => x.OptionId,
                    principalTable: "EventPollOption",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_EventPoll_ClosedOn",
            table: "EventPoll",
            column: "ClosedOn");

        migrationBuilder.CreateIndex(
            name: "IX_EventPoll_CreatorId",
            table: "EventPoll",
            column: "CreatorId");

        migrationBuilder.CreateIndex(
            name: "IX_EventPoll_EventId",
            table: "EventPoll",
            column: "EventId");

        migrationBuilder.CreateIndex(
            name: "IX_EventPollOption_PollId",
            table: "EventPollOption",
            column: "PollId");

        migrationBuilder.CreateIndex(
            name: "IX_EventPollRequiredRoles_RoleId",
            table: "EventPollRequiredRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_EventPollVote_UserId",
            table: "EventPollVote",
            column: "UserId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "EventPollRequiredRoles");

        migrationBuilder.DropTable(
            name: "EventPollVote");

        migrationBuilder.DropTable(
            name: "EventPollOption");

        migrationBuilder.DropTable(
            name: "EventPoll");
    }
}
