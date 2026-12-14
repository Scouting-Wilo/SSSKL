using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SSSKL.Infrastructure.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261214224633_InitialPostgreSql : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Announcement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: true),
                FotoUrl = table.Column<string>(type: "text", nullable: true),
                Url = table.Column<string>(type: "text", nullable: true),
                Order = table.Column<int>(type: "integer", nullable: false),
                IsScheduled = table.Column<bool>(type: "boolean", nullable: false),
                PlannedFrom = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                PlannedTill = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Announcement", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AuditEntry",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                ActorId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                ActorName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TargetType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                TargetId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TargetName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                TargetUserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                TargetUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: true),
                Before = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                After = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntry", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "BlobStorageItem",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                FileName = table.Column<string>(type: "text", nullable: false),
                Uri = table.Column<string>(type: "text", nullable: false),
                ContentType = table.Column<string>(type: "text", nullable: false),
                Discriminator = table.Column<string>(type: "character varying(21)", maxLength: 21, nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_BlobStorageItem", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "GlobalSetting",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                UpdatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GlobalSetting", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OldUserMigration",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Username = table.Column<string>(type: "text", nullable: false),
                Saldo = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OldUserMigration", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OrderRequestKey",
            columns: table => new
            {
                Key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Result = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OrderRequestKey", x => x.Key);
            });

        migrationBuilder.CreateTable(
            name: "ProductCategory",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                SortOrder = table.Column<int>(type: "integer", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductCategory", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RoleId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Achievement",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                AutoAchieve = table.Column<bool>(type: "boolean", nullable: false),
                ImageId = table.Column<Guid>(type: "uuid", nullable: true),
                Action = table.Column<int>(type: "integer", nullable: false),
                ComparisonOperator = table.Column<int>(type: "integer", nullable: false),
                ComparisonValue = table.Column<int>(type: "integer", nullable: false),
                Tier = table.Column<int>(type: "integer", nullable: false),
                ParentAchievementId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Achievement", x => x.Id);
                table.ForeignKey(
                    name: "FK_Achievement_Achievement_ParentAchievementId",
                    column: x => x.ParentAchievementId,
                    principalTable: "Achievement",
                    principalColumn: "Id");
                table.ForeignKey(
                    name: "FK_Achievement_BlobStorageItem_ImageId",
                    column: x => x.ImageId,
                    principalTable: "BlobStorageItem",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Surname = table.Column<string>(type: "text", nullable: false),
                Saldo = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                LastOrdered = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP"),
                ProfileImageId = table.Column<Guid>(type: "uuid", nullable: true),
                Description = table.Column<string>(type: "text", nullable: true),
                LowBalanceNotifiedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CalendarFeedToken = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ArchivedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')"),
                OnboardingDismissedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                FeatureTourSeenOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                SecurityStamp = table.Column<string>(type: "text", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                PhoneNumber = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUsers_BlobStorageItem_ProfileImageId",
                    column: x => x.ProfileImageId,
                    principalTable: "BlobStorageItem",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "Product",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                Price = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                Stock = table.Column<int>(type: "integer", nullable: false),
                EnableLeaderboard = table.Column<bool>(type: "boolean", nullable: false),
                TrackStock = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                ImageId = table.Column<Guid>(type: "uuid", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Product", x => x.Id);
                table.ForeignKey(
                    name: "FK_Product_BlobStorageItem_ImageId",
                    column: x => x.ImageId,
                    principalTable: "BlobStorageItem",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_Product_ProductCategory_CategoryId",
                    column: x => x.CategoryId,
                    principalTable: "ProductCategory",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "AchievementEntry",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                AchievementId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Tier = table.Column<int>(type: "integer", nullable: false),
                HasSeen = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AchievementEntry", x => x.Id);
                table.ForeignKey(
                    name: "FK_AchievementEntry_Achievement_AchievementId",
                    column: x => x.AchievementId,
                    principalTable: "Achievement",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AchievementEntry_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserPasskeys",
            columns: table => new
            {
                CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1024, nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Data = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserPasskeys", x => x.CredentialId);
                table.ForeignKey(
                    name: "FK_AspNetUserPasskeys_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                LoginProvider = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DevicePushToken",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Token = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                Platform = table.Column<int>(type: "integer", nullable: false),
                UpdatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DevicePushToken", x => x.Id);
                table.ForeignKey(
                    name: "FK_DevicePushToken_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Event",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Description = table.Column<string>(type: "text", nullable: false),
                ImageId = table.Column<Guid>(type: "uuid", nullable: true),
                StartDateTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndDateTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatorId = table.Column<string>(type: "text", nullable: false),
                LocationName = table.Column<string>(type: "text", nullable: true),
                Latitude = table.Column<double>(type: "double precision", nullable: true),
                Longitude = table.Column<double>(type: "double precision", nullable: true),
                ResponseDeadline = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                MaxAttendees = table.Column<int>(type: "integer", nullable: true),
                ReminderSentOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Event", x => x.Id);
                table.ForeignKey(
                    name: "FK_Event_AspNetUsers_CreatorId",
                    column: x => x.CreatorId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Event_BlobStorageItem_ImageId",
                    column: x => x.ImageId,
                    principalTable: "BlobStorageItem",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Notification",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Message = table.Column<string>(type: "text", nullable: false),
                IsRead = table.Column<bool>(type: "boolean", nullable: false),
                LinkUri = table.Column<string>(type: "text", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notification", x => x.Id);
                table.ForeignKey(
                    name: "FK_Notification_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "NotificationPreference",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Type = table.Column<int>(type: "integer", nullable: false),
                PushEnabled = table.Column<bool>(type: "boolean", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_NotificationPreference", x => x.Id);
                table.ForeignKey(
                    name: "FK_NotificationPreference_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "PushSubscription",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Endpoint = table.Column<string>(type: "text", nullable: false),
                P256dh = table.Column<string>(type: "text", nullable: false),
                Auth = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PushSubscription", x => x.Id);
                table.ForeignKey(
                    name: "FK_PushSubscription_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Quote",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false),
                DateSaid = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                CreatedById = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Quote", x => x.Id);
                table.ForeignKey(
                    name: "FK_Quote_AspNetUsers_CreatedById",
                    column: x => x.CreatedById,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Reaction",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Content = table.Column<string>(type: "text", nullable: false),
                TargetId = table.Column<Guid>(type: "uuid", nullable: false),
                TargetType = table.Column<int>(type: "integer", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Reaction", x => x.Id);
                table.ForeignKey(
                    name: "FK_Reaction_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SaldoTransfer",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                SenderId = table.Column<string>(type: "text", nullable: false),
                RecipientId = table.Column<string>(type: "text", nullable: false),
                Amount = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                Message = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                RequestKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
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

        migrationBuilder.CreateTable(
            name: "TopUp",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Saldo = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                Description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TopUp", x => x.Id);
                table.ForeignKey(
                    name: "FK_TopUp_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserStats",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                TotalSpent = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                TotalOrders = table.Column<int>(type: "integer", nullable: false),
                TotalItemsBought = table.Column<int>(type: "integer", nullable: false),
                TotalTopUp = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                QuoteCount = table.Column<int>(type: "integer", nullable: false),
                QuoteVotesGiven = table.Column<int>(type: "integer", nullable: false),
                ReactionCount = table.Column<int>(type: "integer", nullable: false),
                LastActivityDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CurrentStreak = table.Column<int>(type: "integer", nullable: false),
                MembershipStartDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                MaxOrdersPerHour = table.Column<int>(type: "integer", nullable: false),
                MinMinutesBetweenOrders = table.Column<int>(type: "integer", nullable: false),
                MinMinutesBetweenTopUp = table.Column<int>(type: "integer", nullable: false),
                MaxSingleTopUp = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                QuoteVotesReceived = table.Column<int>(type: "integer", nullable: false),
                LastOrderDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastTopUpDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                LastStatsRecalculatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserStats", x => x.Id);
                table.ForeignKey(
                    name: "FK_UserStats_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Order",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                ProductNaam = table.Column<string>(type: "text", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                Amount = table.Column<int>(type: "integer", nullable: false),
                Paid = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                PlacedById = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "LOCALTIMESTAMP")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Order", x => x.Id);
                table.ForeignKey(
                    name: "FK_Order_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Order_Product_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Product",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateTable(
            name: "ProductUserStats",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                TotalAmount = table.Column<int>(type: "integer", nullable: false),
                TotalOrders = table.Column<int>(type: "integer", nullable: false),
                TotalSpent = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                LastOrderDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductUserStats", x => x.Id);
                table.ForeignKey(
                    name: "FK_ProductUserStats_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductUserStats_Product_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Product",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventOrganiser",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventOrganiser", x => new { x.EventId, x.UserId });
                table.ForeignKey(
                    name: "FK_EventOrganiser_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventOrganiser_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventPoll",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                CreatorId = table.Column<string>(type: "text", nullable: false),
                Deadline = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ClosedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                ChosenOptionId = table.Column<Guid>(type: "uuid", nullable: true),
                EventId = table.Column<Guid>(type: "uuid", nullable: true),
                ReminderSentOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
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
            name: "EventRequiredRoles",
            columns: table => new
            {
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventRequiredRoles", x => new { x.EventId, x.RoleId });
                table.ForeignKey(
                    name: "FK_EventRequiredRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventRequiredRoles_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EventResponse",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                EventId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EventResponse", x => x.Id);
                table.ForeignKey(
                    name: "FK_EventResponse_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_EventResponse_Event_EventId",
                    column: x => x.EventId,
                    principalTable: "Event",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuoteAuthor",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                ApplicationUserId = table.Column<string>(type: "text", nullable: true),
                CustomName = table.Column<string>(type: "text", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuoteAuthor", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuoteAuthor_AspNetUsers_ApplicationUserId",
                    column: x => x.ApplicationUserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_QuoteAuthor_Quote_QuoteId",
                    column: x => x.QuoteId,
                    principalTable: "Quote",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuoteRequiredRoles",
            columns: table => new
            {
                QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuoteRequiredRoles", x => new { x.QuoteId, x.RoleId });
                table.ForeignKey(
                    name: "FK_QuoteRequiredRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_QuoteRequiredRoles_Quote_QuoteId",
                    column: x => x.QuoteId,
                    principalTable: "Quote",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "QuoteVote",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_QuoteVote", x => x.Id);
                table.ForeignKey(
                    name: "FK_QuoteVote_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_QuoteVote_Quote_QuoteId",
                    column: x => x.QuoteId,
                    principalTable: "Quote",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "OrderCorrection",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                UserId = table.Column<string>(type: "text", nullable: false),
                ProductName = table.Column<string>(type: "text", nullable: false),
                Amount = table.Column<int>(type: "integer", nullable: false),
                Paid = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                OrderCreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                Status = table.Column<int>(type: "integer", nullable: false),
                HandledById = table.Column<string>(type: "text", nullable: true),
                HandledOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                AdminNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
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
            name: "EventPollOption",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                PollId = table.Column<Guid>(type: "uuid", nullable: false),
                StartDateTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                EndDateTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                CreatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false, defaultValueSql: "(now() AT TIME ZONE 'utc')")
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
                PollId = table.Column<Guid>(type: "uuid", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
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
                OptionId = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Answer = table.Column<int>(type: "integer", nullable: false),
                UpdatedOn = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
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
            name: "IX_Achievement_Id",
            table: "Achievement",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Achievement_ImageId",
            table: "Achievement",
            column: "ImageId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Achievement_ParentAchievementId",
            table: "Achievement",
            column: "ParentAchievementId");

        migrationBuilder.CreateIndex(
            name: "IX_AchievementEntry_AchievementId",
            table: "AchievementEntry",
            column: "AchievementId");

        migrationBuilder.CreateIndex(
            name: "IX_AchievementEntry_Id",
            table: "AchievementEntry",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AchievementEntry_UserId",
            table: "AchievementEntry",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserPasskeys_UserId",
            table: "AspNetUserPasskeys",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_CalendarFeedToken",
            table: "AspNetUsers",
            column: "CalendarFeedToken",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUsers_ProfileImageId",
            table: "AspNetUsers",
            column: "ProfileImageId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntry_Action_CreatedOn",
            table: "AuditEntry",
            columns: new[] { "Action", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntry_ActorId_CreatedOn",
            table: "AuditEntry",
            columns: new[] { "ActorId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntry_CreatedOn",
            table: "AuditEntry",
            column: "CreatedOn");

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntry_TargetUserId_CreatedOn",
            table: "AuditEntry",
            columns: new[] { "TargetUserId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_BlobStorageItem_Id",
            table: "BlobStorageItem",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DevicePushToken_Token",
            table: "DevicePushToken",
            column: "Token",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DevicePushToken_UserId",
            table: "DevicePushToken",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Event_CreatorId",
            table: "Event",
            column: "CreatorId");

        migrationBuilder.CreateIndex(
            name: "IX_Event_ImageId",
            table: "Event",
            column: "ImageId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EventOrganiser_UserId",
            table: "EventOrganiser",
            column: "UserId");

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

        migrationBuilder.CreateIndex(
            name: "IX_EventRequiredRoles_RoleId",
            table: "EventRequiredRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_EventResponse_EventId",
            table: "EventResponse",
            column: "EventId");

        migrationBuilder.CreateIndex(
            name: "IX_EventResponse_UserId",
            table: "EventResponse",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_GlobalSetting_Key",
            table: "GlobalSetting",
            column: "Key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notification_Id",
            table: "Notification",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Notification_UserId_IsRead",
            table: "Notification",
            columns: new[] { "UserId", "IsRead" });

        migrationBuilder.CreateIndex(
            name: "IX_NotificationPreference_UserId_Type",
            table: "NotificationPreference",
            columns: new[] { "UserId", "Type" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_OldUserMigration_Username",
            table: "OldUserMigration",
            column: "Username",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Order_ProductId_CreatedOn",
            table: "Order",
            columns: new[] { "ProductId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_Order_UserId_CreatedOn",
            table: "Order",
            columns: new[] { "UserId", "CreatedOn" });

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

        migrationBuilder.CreateIndex(
            name: "IX_Product_CategoryId",
            table: "Product",
            column: "CategoryId");

        migrationBuilder.CreateIndex(
            name: "IX_Product_ImageId",
            table: "Product",
            column: "ImageId");

        migrationBuilder.CreateIndex(
            name: "IX_Product_Name",
            table: "Product",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProductCategory_Name",
            table: "ProductCategory",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProductUserStats_ProductId",
            table: "ProductUserStats",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_ProductUserStats_UserId_ProductId",
            table: "ProductUserStats",
            columns: new[] { "UserId", "ProductId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscription_Id",
            table: "PushSubscription",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PushSubscription_UserId_Endpoint",
            table: "PushSubscription",
            columns: new[] { "UserId", "Endpoint" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Quote_CreatedById",
            table: "Quote",
            column: "CreatedById");

        migrationBuilder.CreateIndex(
            name: "IX_Quote_Id",
            table: "Quote",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteAuthor_ApplicationUserId",
            table: "QuoteAuthor",
            column: "ApplicationUserId");

        migrationBuilder.CreateIndex(
            name: "IX_QuoteAuthor_Id",
            table: "QuoteAuthor",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteAuthor_QuoteId",
            table: "QuoteAuthor",
            column: "QuoteId");

        migrationBuilder.CreateIndex(
            name: "IX_QuoteRequiredRoles_RoleId",
            table: "QuoteRequiredRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "IX_QuoteVote_Id",
            table: "QuoteVote",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteVote_QuoteId_UserId",
            table: "QuoteVote",
            columns: new[] { "QuoteId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_QuoteVote_UserId",
            table: "QuoteVote",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Reaction_Id",
            table: "Reaction",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Reaction_TargetId_TargetType",
            table: "Reaction",
            columns: new[] { "TargetId", "TargetType" });

        migrationBuilder.CreateIndex(
            name: "IX_Reaction_UserId",
            table: "Reaction",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_RecipientId_CreatedOn",
            table: "SaldoTransfer",
            columns: new[] { "RecipientId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_RequestKey",
            table: "SaldoTransfer",
            column: "RequestKey",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SaldoTransfer_SenderId_CreatedOn",
            table: "SaldoTransfer",
            columns: new[] { "SenderId", "CreatedOn" });

        migrationBuilder.CreateIndex(
            name: "IX_TopUp_UserId",
            table: "TopUp",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_UserStats_Id",
            table: "UserStats",
            column: "Id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserStats_UserId",
            table: "UserStats",
            column: "UserId",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AchievementEntry");

        migrationBuilder.DropTable(
            name: "Announcement");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserPasskeys");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "AuditEntry");

        migrationBuilder.DropTable(
            name: "DevicePushToken");

        migrationBuilder.DropTable(
            name: "EventOrganiser");

        migrationBuilder.DropTable(
            name: "EventPollRequiredRoles");

        migrationBuilder.DropTable(
            name: "EventPollVote");

        migrationBuilder.DropTable(
            name: "EventRequiredRoles");

        migrationBuilder.DropTable(
            name: "EventResponse");

        migrationBuilder.DropTable(
            name: "GlobalSetting");

        migrationBuilder.DropTable(
            name: "Notification");

        migrationBuilder.DropTable(
            name: "NotificationPreference");

        migrationBuilder.DropTable(
            name: "OldUserMigration");

        migrationBuilder.DropTable(
            name: "OrderCorrection");

        migrationBuilder.DropTable(
            name: "OrderRequestKey");

        migrationBuilder.DropTable(
            name: "ProductUserStats");

        migrationBuilder.DropTable(
            name: "PushSubscription");

        migrationBuilder.DropTable(
            name: "QuoteAuthor");

        migrationBuilder.DropTable(
            name: "QuoteRequiredRoles");

        migrationBuilder.DropTable(
            name: "QuoteVote");

        migrationBuilder.DropTable(
            name: "Reaction");

        migrationBuilder.DropTable(
            name: "SaldoTransfer");

        migrationBuilder.DropTable(
            name: "TopUp");

        migrationBuilder.DropTable(
            name: "UserStats");

        migrationBuilder.DropTable(
            name: "Achievement");

        migrationBuilder.DropTable(
            name: "EventPollOption");

        migrationBuilder.DropTable(
            name: "Order");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "Quote");

        migrationBuilder.DropTable(
            name: "EventPoll");

        migrationBuilder.DropTable(
            name: "Product");

        migrationBuilder.DropTable(
            name: "Event");

        migrationBuilder.DropTable(
            name: "ProductCategory");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "BlobStorageItem");
    }
}
