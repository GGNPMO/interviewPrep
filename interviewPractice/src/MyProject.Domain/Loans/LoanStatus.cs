namespace MyProject.Domain.Loans;

/// <summary>
/// Life cycle of a loan. Only these transitions are allowed:
/// <code>
///   Applied ──Approve──► Approved ──Disburse──► Disbursed ──(fully repaid)──► Closed
///      └─────Reject──► Rejected
/// </code>
/// Explicit numbers: the values are stored in the database, so never renumber them.
/// </summary>
public enum LoanStatus
{
    Applied = 1,
    Approved = 2,
    Rejected = 3,
    Disbursed = 4,
    Closed = 5,
}
