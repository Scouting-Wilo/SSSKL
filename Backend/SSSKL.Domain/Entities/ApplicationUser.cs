using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace SSSKL.Domain.Entities
{
    public class ApplicationUser : IdentityUser
    {
        [PersonalData]
        public string Name { get; set; } = string.Empty;
        [PersonalData]
        public string Surname { get; set; } = string.Empty;
        [PersonalData]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Saldo { get; set; }
        [PersonalData]
        public IEnumerable<Order> Orders { get; set; } = new List<Order>();
        [PersonalData]
        public IEnumerable<TopUp> TopUps { get; set; } = new List<TopUp>();
        public IEnumerable<AchievementEntry> CompletedAchievements { get; set; } = new List<AchievementEntry>();
        public DateTime LastOrdered { get; set; } = DateTime.Now;
        public Guid? ProfileImageId { get; set; }
        public UserImage? ProfileImage { get; set; }
        [PersonalData]
        public string? Description { get; set; }
        /// <summary>When the last low-saldo push was sent; the weekly reminder while negative counts from it.</summary>
        public DateTime? LowBalanceNotifiedOn { get; set; }
        /// <summary>Secret token in the user's calendar feed URL; null until they first ask for the feed.</summary>
        public string? CalendarFeedToken { get; set; }
        /// <summary>
        /// When the account was archived (deleted by the member or an admin): personal data is anonymised and the
        /// account can't sign in, but orders, top-ups and the saldo stay for the bookkeeping. Null for active accounts.
        /// </summary>
        public DateTime? ArchivedOn { get; set; }
        /// <summary>
        /// When the account was created (UTC). Accounts that existed before this was tracked carry the date of
        /// the migration that added it.
        /// </summary>
        public DateTime CreatedOn { get; set; } = DateTime.UtcNow;
        /// <summary>When the member closed the onboarding checklist; null while it still shows.</summary>
        public DateTime? OnboardingDismissedOn { get; set; }
        /// <summary>
        /// When the member last saw the "Ontdek SSSKL" page (UTC); null until then. It opens by itself again when an
        /// admin resets it for everyone (global setting <c>FeatureTourResetOn</c>) after this moment.
        /// </summary>
        public DateTime? FeatureTourSeenOn { get; set; }
        /// <summary>
        /// The member's birthday, day and month only (no year): opt-in, null until they add it. Shown on the
        /// "Vandaag" strip, the live display and in the calendar feed.
        /// </summary>
        [PersonalData]
        public int? BirthdayMonth { get; set; }
        [PersonalData]
        public int? BirthdayDay { get; set; }

        
        public string FullName
        {
            get
            {
                var hasName = !string.IsNullOrWhiteSpace(Name);
                var hasSurname = !string.IsNullOrWhiteSpace(Surname);

                if (hasName && hasSurname)
                {
                    var initial = Surname!.FirstOrDefault();
                    return $"{Name} {initial}";
                }
                if (hasName) return Name!;
                if (hasSurname) return Surname!;

                return UserName ?? string.Empty;
            }
        }
    }

}
