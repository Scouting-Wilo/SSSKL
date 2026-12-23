namespace SSSKL.Contracts.Dto.Api.v1;

/// <summary>The treasurer's overview ("Penningmeester"): what members hold and owe, and money per month.</summary>
public class TreasuryDto
{
    /// <summary>All saldos added up.</summary>
    public decimal TotalSaldo { get; set; }

    /// <summary>The positive saldos added up: what the club holds for its members.</summary>
    public decimal TotalCredit { get; set; }

    /// <summary>The negative saldos added up, as a positive amount: what members owe the club.</summary>
    public decimal TotalDebt { get; set; }

    /// <summary>Accounts with a negative saldo, lowest first (archived ones too: their debt is still owed).</summary>
    public List<TreasuryDebtorDto> Debtors { get; set; } = new();

    /// <summary>The last months in the club's time zone, newest first, the current month included.</summary>
    public List<TreasuryMonthDto> Months { get; set; } = new();
}

public class TreasuryDebtorDto
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public decimal Saldo { get; set; }
    public DateTime? LastOrderOn { get; set; }
    public DateTime? ArchivedOn { get; set; }
}

public class TreasuryMonthDto
{
    /// <summary>yyyy-MM.</summary>
    public string Month { get; set; } = string.Empty;

    /// <summary>What the orders that month cost (orders an approved correction took back are gone).</summary>
    public decimal Revenue { get; set; }

    public int Items { get; set; }

    /// <summary>Top-ups that month.</summary>
    public decimal TopUps { get; set; }

    /// <summary>Charges (negative top-ups, such as contributions) that month, as a positive amount.</summary>
    public decimal Charges { get; set; }
}
