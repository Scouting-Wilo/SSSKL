namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>What waits for an admin: the "Te doen" page and the counts in the admin menu.</summary>
public class AdminTodoDto
{
    /// <summary>Self-registered accounts waiting for approval.</summary>
    public int PendingAccounts { get; set; }

    /// <summary>"Klopt niet?" requests nobody handled yet.</summary>
    public int OpenCorrections { get; set; }

    public int OpenProductWishes { get; set; }

    /// <summary>Products whose stock is tracked and at or below the <c>LowStockThreshold</c> setting.</summary>
    public int LowStockProducts { get; set; }

    /// <summary>Members below <see cref="MinimumSaldo"/> (or below € 0 without one).</summary>
    public int MembersBelowMinimum { get; set; }

    /// <summary>The <c>MinimumSaldo</c> setting; null: none, then <see cref="MembersBelowMinimum"/> counts negative saldos.</summary>
    public decimal? MinimumSaldo { get; set; }

    public int LowStockThreshold { get; set; }

    /// <summary>Everything above added up (the badge on "Te doen").</summary>
    public int Total => PendingAccounts + OpenCorrections + OpenProductWishes + LowStockProducts + MembersBelowMinimum;
}
