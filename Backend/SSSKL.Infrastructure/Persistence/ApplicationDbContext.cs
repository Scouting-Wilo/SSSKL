using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using SSSKL.Domain.Entities;

namespace SSSKL.Infrastructure.Persistence
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<Product> Product { get; set; } = default!;
        public DbSet<ProductCategory> ProductCategory { get; set; } = default!;
        public DbSet<ProductImage> ProductImage { get; set; } = default!;
        public DbSet<LiveDisplayMeme> LiveDisplayMeme { get; set; } = default!;
        public DbSet<OldUserMigration> OldUserMigration { get; set; } = default!;
        public DbSet<Order> Order { get; set; } = default!;
        public DbSet<TopUp> TopUp { get; set; } = default!;
        public DbSet<Announcement> Announcement { get; set; } = default!;
        public DbSet<BlobStorageItem> BlobStorageItem { get; set; } = default!;
        public DbSet<AchievementImage> AchievementImage { get; set; } = default!;
        public DbSet<Achievement> Achievement { get; set; } = default!;
        public DbSet<AchievementEntry> AchievementEntry { get; set; } = default!;
        public DbSet<UserStat> UserStats { get; set; } = default!;
        public DbSet<ProductUserStat> ProductUserStats { get; set; } = default!;
        public DbSet<Event> Event { get; set; } = default!;
        public DbSet<EventResponse> EventResponse { get; set; } = default!;
        public DbSet<EventImage> EventImage { get; set; } = default!;
        public DbSet<EventPhoto> EventPhoto { get; set; } = default!;
        public DbSet<EventOrganiser> EventOrganiser { get; set; } = default!;
        public DbSet<EventBringItem> EventBringItem { get; set; } = default!;
        public DbSet<EventPoll> EventPoll { get; set; } = default!;
        public DbSet<EventPollOption> EventPollOption { get; set; } = default!;
        public DbSet<EventPollVote> EventPollVote { get; set; } = default!;
        public DbSet<UserImage> UserImage { get; set; } = default!;
        public DbSet<GlobalSetting> GlobalSetting { get; set; } = default!;
        public DbSet<Reaction> Reaction { get; set; } = default!;
        public DbSet<Notification> Notification { get; set; } = default!;
        public DbSet<PushSubscription> PushSubscription { get; set; } = default!;
        public DbSet<DevicePushToken> DevicePushToken { get; set; } = default!;
        public DbSet<NotificationPreference> NotificationPreference { get; set; } = default!;
        public DbSet<Quote> Quote { get; set; } = default!;
        public DbSet<QuoteAuthor> QuoteAuthor { get; set; } = default!;
        public DbSet<QuoteVote> QuoteVote { get; set; } = default!;
        public DbSet<OrderCorrection> OrderCorrection { get; set; } = default!;
        public DbSet<OrderRequestKey> OrderRequestKey { get; set; } = default!;
        public DbSet<AuditEntry> AuditEntry { get; set; } = default!;
        public DbSet<SaldoTransfer> SaldoTransfer { get; set; } = default!;
        public DbSet<ProductWish> ProductWish { get; set; } = default!;
        public DbSet<InviteLink> InviteLink { get; set; } = default!;
        public DbSet<ProductWishVote> ProductWishVote { get; set; } = default!;
        public DbSet<GiftDraw> GiftDraw { get; set; } = default!;
        public DbSet<GiftDrawParticipant> GiftDrawParticipant { get; set; } = default!;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Column defaults for "now". SQL Server (and SQLite, through SqliteFunctionsInterceptor) take GETDATE()/
            // GETUTCDATE(); PostgreSQL has its own functions. Columns are timestamp without time zone there, like
            // datetime2 on SQL Server.
            var postgres = Database.IsNpgsql();
            var localNow = postgres ? "LOCALTIMESTAMP" : "GETDATE()";
            var utcNow = postgres ? "(now() AT TIME ZONE 'utc')" : "GETUTCDATE()";
            
            builder.Entity<Announcement>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);

            // Users are archived (anonymised), never deleted, so their orders and top-ups stay for the bookkeeping.
            // Restrict makes the database refuse a hard delete of a user who still has them.
            builder.Entity<ApplicationUser>()
                .HasMany<Order>(e => e.Orders)
                .WithOne(e => e.User)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ApplicationUser>()
                .HasMany<TopUp>(e => e.TopUps)
                .WithOne(e => e.User)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<ApplicationUser>()
                .Property(s => s.LastOrdered )
                .HasDefaultValueSql(localNow);
            builder.Entity<ApplicationUser>()
                .HasMany<AchievementEntry>(e => e.CompletedAchievements)
                .WithOne(e => e.User)
                .OnDelete(DeleteBehavior.Cascade);
            
            builder.Entity<Order>()
                .HasOne(e => e.Product)
                .WithMany(e => e.Orders)
                .OnDelete(DeleteBehavior.SetNull);
            
            builder.Entity<OldUserMigration>()
                .HasIndex(p => p.Username)
                .IsUnique();
            builder.Entity<OldUserMigration>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);

            builder.Entity<Product>()
                .HasIndex(p => p.Name)
                .IsUnique();
            builder.Entity<Product>()
                .Property(p => p.TrackStock)
                .HasDefaultValue(true);
            // Deleting a category moves its products to "no category"; the image row goes with the product
            // (its handler deletes the blob file).
            builder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany()
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.SetNull);
            builder.Entity<Product>()
                .HasOne(p => p.Image)
                .WithMany()
                .HasForeignKey(p => p.ImageId)
                .OnDelete(DeleteBehavior.SetNull);
            builder.Entity<ProductCategory>()
                .Property(c => c.Name)
                .HasMaxLength(Domain.Entities.ProductCategory.MaxNameLength);
            builder.Entity<ProductCategory>()
                .HasIndex(c => c.Name)
                .IsUnique();
            builder.Entity<Order>()
                .Property(o => o.PlacedById)
                .HasMaxLength(450);
            builder.Entity<ApplicationUser>()
                .Property(u => u.CalendarFeedToken)
                .HasMaxLength(64);
            builder.Entity<ApplicationUser>()
                .HasIndex(u => u.CalendarFeedToken)
                .IsUnique();
            // Existing accounts get the migration's date; the retention cleanup filters on it.
            builder.Entity<ApplicationUser>()
                .Property(u => u.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<ApplicationUser>()
                .Property(u => u.OnboardingDismissedOn)
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            builder.Entity<ApplicationUser>()
                .Property(u => u.FeatureTourSeenOn)
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            builder.Entity<Product>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            
            builder.Entity<Order>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            // Supports personal order history and leaderboard time-window filters without scanning (UserId/ProductId are shadow FK properties)
            builder.Entity<Order>()
                .HasIndex("UserId", "CreatedOn");
            builder.Entity<Order>()
                .HasIndex("ProductId", "CreatedOn");
            // The admin order list and the live display's latest orders sort or filter on the time alone
            builder.Entity<Order>()
                .HasIndex(o => o.CreatedOn);
            
            builder.Entity<TopUp>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            builder.Entity<TopUp>()
                .Property(t => t.Description)
                .HasMaxLength(Domain.Entities.TopUp.MaxDescriptionLength);
            // Personal saldo history (newest first) and the admin top-up list, like the order indexes
            builder.Entity<TopUp>()
                .HasIndex("UserId", "CreatedOn");
            builder.Entity<TopUp>()
                .HasIndex(t => t.CreatedOn);
            
            // These unique Id indexes repeat the primary key, but SQL Server may have bound the foreign keys that point
            // at these tables to them (it can't drop them then), so they stay. Unreferenced tables no longer have one.
            builder.Entity<AchievementImage>()
                .HasIndex(p => p.Id)
                .IsUnique();
            builder.Entity<AchievementImage>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            
            builder.Entity<Achievement>()
                .HasIndex(p => p.Id)
                .IsUnique();
            builder.Entity<Achievement>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            builder.Entity<Achievement>()
                .HasOne(e => e.Image)
                .WithOne(e => e.Achievement)
                .IsRequired(false)
                .HasForeignKey<Achievement>("ImageId")
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Achievement>()
                .Property(e => e.Action)
                .HasConversion<int>();
            builder.Entity<Achievement>()
                .Property(e => e.ComparisonOperator)
                .HasConversion<int>();
            builder.Entity<Achievement>()
                .HasMany<AchievementEntry>(e => e.CompletedEntries)
                .WithOne(e => e.Achievement)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Achievement>()
                .HasOne(e => e.ParentAchievement)
                .WithMany()
                .HasForeignKey(e => e.ParentAchievementId)
                .OnDelete(DeleteBehavior.NoAction);
            
            builder.Entity<UserStat>()
                .HasIndex(p => p.UserId)
                .IsUnique();
            builder.Entity<UserStat>()
                .HasOne(e => e.User)
                .WithOne()
                .HasForeignKey<UserStat>(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ProductUserStat>()
                .HasIndex(p => new { p.UserId, p.ProductId })
                .IsUnique();
            builder.Entity<ProductUserStat>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<ProductUserStat>()
                .HasOne(e => e.Product)
                .WithMany()
                .HasForeignKey(e => e.ProductId)
                .OnDelete(DeleteBehavior.Cascade);
            
            builder.Entity<AchievementEntry>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            builder.Entity<AchievementEntry>()
                .Property(s => s.HasSeen )
                .HasDefaultValue(false);

            builder.Entity<Event>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Event>()
                .Property(e => e.StartDateTime)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Event>()
                .Property(e => e.EndDateTime)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Event>()
                .Property(e => e.ResponseDeadline)
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            builder.Entity<Event>()
                .HasOne(e => e.Creator)
                .WithMany()
                .HasForeignKey(e => e.CreatorId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Event>()
                .HasOne(e => e.Image)
                .WithOne(e => e.Event)
                .IsRequired(false)
                .HasForeignKey<Event>("ImageId")
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Event>()
                .HasMany(e => e.RequiredRoles)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "EventRequiredRoles",
                    j => j.HasOne<IdentityRole>().WithMany().HasForeignKey("RoleId"),
                    j => j.HasOne<Event>().WithMany().HasForeignKey("EventId")
                );

            builder.Entity<EventOrganiser>()
                .HasKey(o => new { o.EventId, o.UserId });
            builder.Entity<EventOrganiser>()
                .HasOne(o => o.Event)
                .WithMany(e => e.Organisers)
                .HasForeignKey(o => o.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EventOrganiser>()
                .HasOne(o => o.User)
                .WithMany()
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<EventResponse>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<EventResponse>()
                .HasOne(e => e.Event)
                .WithMany(e => e.Responses)
                .HasForeignKey(e => e.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EventResponse>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EventResponse>()
                .Property(e => e.Status)
                .HasConversion<int>();
            builder.Entity<EventResponse>()
                .Property(e => e.Note)
                .HasMaxLength(Domain.Entities.EventResponse.MaxNoteLength);

            builder.Entity<EventBringItem>()
                .Property(i => i.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<EventBringItem>()
                .Property(i => i.ClaimedOn)
                .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            builder.Entity<EventBringItem>()
                .Property(i => i.Name)
                .HasMaxLength(Domain.Entities.EventBringItem.MaxNameLength);
            builder.Entity<EventBringItem>()
                .HasOne(i => i.Event)
                .WithMany()
                .HasForeignKey(i => i.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EventBringItem>()
                .HasOne(i => i.ClaimedBy)
                .WithMany()
                .HasForeignKey(i => i.ClaimedById)
                .OnDelete(DeleteBehavior.SetNull);
            builder.Entity<EventBringItem>()
                .HasIndex(i => new { i.EventId, i.CreatedOn });

            // The event's delete handler removes the blobs first; the rows go with the event.
            builder.Entity<EventPhoto>()
                .HasOne(p => p.Event)
                .WithMany()
                .HasForeignKey(p => p.EventId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<EventPhoto>()
                .HasOne(p => p.UploadedBy)
                .WithMany()
                .HasForeignKey(p => p.UploadedById)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<EventPhoto>()
                .Property(p => p.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<EventPhoto>()
                .HasIndex(p => new { p.EventId, p.CreatedOn });
            builder.Entity<EventPhoto>()
                .HasIndex(p => p.CreatedOn);

            ConfigureEventPolls(builder, utcNow);
            ConfigureProductWishes(builder, utcNow);
            ConfigureInviteLinks(builder, utcNow);
            ConfigureGiftDraws(builder, utcNow);

            builder.Entity<EventImage>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

            builder.Entity<UserImage>()
                .HasIndex(p => p.Id)
                .IsUnique();
            builder.Entity<UserImage>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<UserImage>()
                .HasOne(e => e.User)
                .WithOne(e => e.ProfileImage)
                .HasForeignKey<ApplicationUser>(e => e.ProfileImageId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<GlobalSetting>()
                .HasIndex(p => p.Key)
                .IsUnique();
            builder.Entity<GlobalSetting>()
                .Property(s => s.CreatedOn )
                .HasDefaultValueSql(localNow);
            builder.Entity<GlobalSetting>()
                .Property(s => s.UpdatedOn)
                .HasDefaultValueSql(localNow);

            builder.Entity<Reaction>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Reaction>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Reaction>()
                .HasIndex(p => new { p.TargetId, p.TargetType });

            builder.Entity<Notification>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Notification>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            // Supports unread-count/unread-only queries without scanning all of a user's notifications
            builder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead });
            // The notification list pages through a user's notifications newest first
            builder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.CreatedOn });

            builder.Entity<PushSubscription>()
                .HasIndex(p => new { p.UserId, p.Endpoint })
                .IsUnique();
            builder.Entity<PushSubscription>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<PushSubscription>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<DevicePushToken>(entity =>
            {
                entity.Property(t => t.Token).HasMaxLength(512).IsRequired();
                entity.Property(t => t.UserId).IsRequired();
                // FCM tokens are ~160 characters and APNs tokens 64; 512 keeps the unique index within SQL Server's key size.
                entity.HasIndex(t => t.Token).IsUnique();
                entity.HasIndex(t => t.UserId);
                entity.Property(t => t.CreatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                entity.Property(t => t.UpdatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                entity.HasOne(t => t.User)
                    .WithMany()
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<OrderCorrection>(entity =>
            {
                entity.Property(c => c.UserId).IsRequired();
                entity.Property(c => c.Reason).HasMaxLength(500).IsRequired();
                entity.Property(c => c.AdminNote).HasMaxLength(500);
                entity.Property(c => c.Paid).HasColumnType("decimal(18,2)");
                entity.Property(c => c.CreatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                entity.HasIndex(c => new { c.Status, c.CreatedOn });
                entity.HasIndex(c => c.OrderId);
                // Deleting the order (approval, or an admin by hand) keeps the request as history:
                // OrderRepository.Delete clears OrderId first. Not SET NULL in the database, because SQL Server
                // refuses it next to the cascade from users to orders and to these requests.
                entity.HasOne(c => c.Order)
                    .WithMany()
                    .HasForeignKey(c => c.OrderId)
                    .OnDelete(DeleteBehavior.ClientSetNull);
                entity.HasOne(c => c.User)
                    .WithMany()
                    .HasForeignKey(c => c.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                // SQL Server refuses a second cascade path to the users table.
                entity.HasOne(c => c.HandledBy)
                    .WithMany()
                    .HasForeignKey(c => c.HandledById)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            builder.Entity<SaldoTransfer>(entity =>
            {
                entity.Property(t => t.SenderId).IsRequired();
                entity.Property(t => t.RecipientId).IsRequired();
                entity.Property(t => t.Amount).HasColumnType("decimal(18,2)");
                entity.Property(t => t.Message).HasMaxLength(Domain.Entities.SaldoTransfer.MaxMessageLength);
                entity.Property(t => t.RequestKey).HasMaxLength(Domain.Entities.SaldoTransfer.MaxRequestKeyLength);
                entity.Property(t => t.CreatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                // Unique, so a retried request can't book twice (SQL Server filters out the NULLs).
                entity.HasIndex(t => t.RequestKey).IsUnique();
                entity.HasIndex(t => new { t.SenderId, t.CreatedOn });
                entity.HasIndex(t => new { t.RecipientId, t.CreatedOn });
                // Users are archived, never deleted: like orders and top-ups, a transfer blocks a hard delete.
                entity.HasOne(t => t.Sender)
                    .WithMany()
                    .HasForeignKey(t => t.SenderId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(t => t.Recipient)
                    .WithMany()
                    .HasForeignKey(t => t.RecipientId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<OrderRequestKey>(entity =>
            {
                entity.HasKey(k => k.Key);
                // A user id (36) plus the client's key (at most 100, checked by the controller).
                entity.Property(k => k.Key).HasMaxLength(200);
                entity.Property(k => k.RequestHash).HasMaxLength(64).IsRequired();
                entity.Property(k => k.Result).IsRequired();
                entity.HasIndex(k => k.CreatedOn);
            });

            // No foreign keys: entries outlive the users and records they name.
            builder.Entity<AuditEntry>(entity =>
            {
                entity.Property(e => e.ActorId).HasMaxLength(450);
                entity.Property(e => e.ActorName).HasMaxLength(256);
                entity.Property(e => e.Action).HasMaxLength(64).IsRequired();
                entity.Property(e => e.TargetType).HasMaxLength(64).IsRequired();
                entity.Property(e => e.TargetId).HasMaxLength(450);
                entity.Property(e => e.TargetName).HasMaxLength(256);
                entity.Property(e => e.TargetUserId).HasMaxLength(450);
                entity.Property(e => e.TargetUserName).HasMaxLength(256);
                entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");
                entity.Property(e => e.Before).HasMaxLength(4000);
                entity.Property(e => e.After).HasMaxLength(4000);
                entity.Property(e => e.CreatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                entity.HasIndex(e => e.CreatedOn);
                entity.HasIndex(e => new { e.Action, e.CreatedOn });
                entity.HasIndex(e => new { e.TargetUserId, e.CreatedOn });
                entity.HasIndex(e => new { e.ActorId, e.CreatedOn });
            });

            builder.Entity<NotificationPreference>(entity =>
            {
                entity.Property(p => p.UserId).IsRequired();
                entity.HasIndex(p => new { p.UserId, p.Type }).IsUnique();
                entity.HasOne(p => p.User)
                    .WithMany()
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Quote>()
                .HasIndex(p => p.Id)
                .IsUnique();
            builder.Entity<Quote>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Quote>()
                .Property(e => e.DateSaid)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<Quote>()
                .HasOne(e => e.CreatedBy)
                .WithMany()
                .HasForeignKey(e => e.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<Quote>()
                .HasMany(e => e.Authors)
                .WithOne(e => e.Quote)
                .HasForeignKey(e => e.QuoteId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<Quote>()
                .HasMany(e => e.VisibleToRoles)
                .WithMany()
                .UsingEntity<Dictionary<string, object>>(
                    "QuoteRequiredRoles",
                    j => j.HasOne<IdentityRole>().WithMany().HasForeignKey("RoleId"),
                    j => j.HasOne<Quote>().WithMany().HasForeignKey("QuoteId")
                );

            builder.Entity<QuoteAuthor>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<QuoteAuthor>()
                .HasOne(e => e.ApplicationUser)
                .WithMany()
                .HasForeignKey(e => e.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<QuoteVote>()
                .Property(s => s.CreatedOn)
                .HasDefaultValueSql(utcNow)
                .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
            builder.Entity<QuoteVote>()
                .HasOne(e => e.Quote)
                .WithMany()
                .HasForeignKey(e => e.QuoteId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<QuoteVote>()
                .HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<QuoteVote>()
                .HasIndex(p => new { p.QuoteId, p.UserId })
                .IsUnique();
        }

        private static void ConfigureInviteLinks(ModelBuilder builder, string utcNow)
        {
            builder.Entity<InviteLink>(link =>
            {
                link.Property(l => l.Code).IsRequired().HasMaxLength(Domain.Entities.InviteLink.CodeLength);
                link.HasIndex(l => l.Code).IsUnique();
                link.Property(l => l.Note).HasMaxLength(Domain.Entities.InviteLink.MaxNoteLength);
                link.Property(l => l.CreatedById).IsRequired().HasMaxLength(450);
                link.Property(l => l.CreatedByName).IsRequired().HasMaxLength(200);
                link.Property(l => l.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                link.Property(l => l.ExpiresOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                link.Property(l => l.RevokedOn)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
            });
        }

        private static void ConfigureGiftDraws(ModelBuilder builder, string utcNow)
        {
            builder.Entity<GiftDraw>(draw =>
            {
                draw.Property(d => d.Name).IsRequired().HasMaxLength(Domain.Entities.GiftDraw.MaxNameLength);
                draw.Property(d => d.Description).HasMaxLength(Domain.Entities.GiftDraw.MaxDescriptionLength);
                draw.Property(d => d.Budget).HasColumnType("decimal(18,2)");
                draw.Property(d => d.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                draw.Property(d => d.DrawnOn)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
                // Members are archived, never deleted (Restrict also avoids a second cascade path to the participants).
                draw.HasOne(d => d.CreatedBy)
                    .WithMany()
                    .HasForeignKey(d => d.CreatedById)
                    .OnDelete(DeleteBehavior.Restrict);
                draw.HasIndex(d => d.CreatedOn);
            });

            builder.Entity<GiftDrawParticipant>(participant =>
            {
                participant.Property(p => p.Wishlist).HasMaxLength(Domain.Entities.GiftDrawParticipant.MaxWishlistLength);
                participant.Property(p => p.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                participant.HasOne(p => p.GiftDraw)
                    .WithMany()
                    .HasForeignKey(p => p.GiftDrawId)
                    .OnDelete(DeleteBehavior.Cascade);
                participant.HasOne(p => p.User)
                    .WithMany()
                    .HasForeignKey(p => p.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                participant.HasOne(p => p.Recipient)
                    .WithMany()
                    .HasForeignKey(p => p.RecipientId)
                    .OnDelete(DeleteBehavior.Restrict);
                participant.HasIndex(p => new { p.GiftDrawId, p.UserId }).IsUnique();
            });
        }

        private static void ConfigureProductWishes(ModelBuilder builder, string utcNow)
        {
            builder.Entity<ProductWish>(wish =>
            {
                wish.Property(w => w.Name).IsRequired().HasMaxLength(Domain.Entities.ProductWish.MaxNameLength);
                wish.Property(w => w.Note).HasMaxLength(Domain.Entities.ProductWish.MaxNoteLength);
                wish.Property(w => w.Status).HasConversion<int>();
                wish.Property(w => w.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                wish.Property(w => w.StatusChangedOn)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
                // Members are archived, never deleted (Restrict also avoids a second cascade path to the votes).
                wish.HasOne(w => w.CreatedBy)
                    .WithMany()
                    .HasForeignKey(w => w.CreatedById)
                    .OnDelete(DeleteBehavior.Restrict);
                wish.HasIndex(w => new { w.Status, w.CreatedOn });
            });

            builder.Entity<ProductWishVote>(vote =>
            {
                vote.Property(v => v.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                vote.HasOne(v => v.ProductWish)
                    .WithMany()
                    .HasForeignKey(v => v.ProductWishId)
                    .OnDelete(DeleteBehavior.Cascade);
                vote.HasOne(v => v.User)
                    .WithMany()
                    .HasForeignKey(v => v.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
                vote.HasIndex(v => new { v.ProductWishId, v.UserId }).IsUnique();
            });
        }

        private static void ConfigureEventPolls(ModelBuilder builder, string utcNow)
        {
            builder.Entity<EventPoll>(poll =>
            {
                poll.Property(p => p.Title).IsRequired().HasMaxLength(200);
                poll.Property(p => p.Description).IsRequired().HasMaxLength(2000);
                poll.Property(p => p.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                poll.Property(p => p.Deadline)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
                poll.Property(p => p.ClosedOn)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
                poll.HasOne(p => p.Creator)
                    .WithMany()
                    .HasForeignKey(p => p.CreatorId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Restrict);
                poll.HasOne(p => p.Event)
                    .WithMany()
                    .HasForeignKey(p => p.EventId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.SetNull);
                poll.HasMany(p => p.RequiredRoles)
                    .WithMany()
                    .UsingEntity<Dictionary<string, object>>(
                        "EventPollRequiredRoles",
                        j => j.HasOne<IdentityRole>().WithMany().HasForeignKey("RoleId"),
                        j => j.HasOne<EventPoll>().WithMany().HasForeignKey("PollId"));
                poll.HasIndex(p => p.ClosedOn);
            });

            builder.Entity<EventPollOption>(option =>
            {
                option.Property(o => o.CreatedOn)
                    .HasDefaultValueSql(utcNow)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                option.Property(o => o.StartDateTime)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                option.Property(o => o.EndDateTime)
                    .HasConversion(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
                option.HasOne(o => o.Poll)
                    .WithMany(p => p.Options)
                    .HasForeignKey(o => o.PollId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<EventPollVote>(vote =>
            {
                vote.HasKey(v => new { v.OptionId, v.UserId });
                vote.Property(v => v.Answer).HasConversion<int>();
                vote.Property(v => v.UpdatedOn)
                    .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
                vote.HasOne(v => v.Option)
                    .WithMany(o => o.Votes)
                    .HasForeignKey(v => v.OptionId)
                    .OnDelete(DeleteBehavior.Cascade);
                vote.HasOne(v => v.User)
                    .WithMany()
                    .HasForeignKey(v => v.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
