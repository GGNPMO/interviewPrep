namespace Microfinance.Domain.Loans;

/// <summary>
/// The life cycle of a loan. Only these transitions are allowed:
/// <code>
///   Applied ──Approve──► Approved ──Disburse──► Disbursed ──(fully repaid)──► Closed
///      └─────Reject──► Rejected
/// </code>
/// </summary>
/// <remarks>Explicit numbers: values may be stored in the database, so they must never be renumbered.</remarks>
public enum LoanStatus
{
    Applied = 1,
    Approved = 2,
    Rejected = 3,
    Disbursed = 4,
    Closed = 5,
}
