using System.Globalization;
using Dapper;
using Microsoft.Data.Sqlite;
using MyProject.Application.Loans;
using MyProject.Domain.Borrowers;
using MyProject.Domain.Branches;
using MyProject.Domain.Common;
using MyProject.Domain.Loans;
using MyProject.Domain.Products;
using MyProject.Domain.Staff;

namespace MyProject.Infrastructure.Persistence;

/// <summary>
/// ADAPTER: implements the Application's <see cref="ILoanRepository"/> port with SQLite and Dapper.
/// </summary>
/// <remarks>
/// <para>The flow is: Loan (domain) ⇄ LoanRow (table shape) ⇄ SQL. Dapper only ever sees <see cref="LoanRow"/>,
/// so the domain class needs no public setters, no parameterless constructor and no attributes.</para>
/// <para>Scope of this example: the loan "header" only. Installments would go in a child table,
/// saved in the same transaction.</para>
/// </remarks>
public sealed class LoanRepository(string connectionString) : ILoanRepository
{
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>Creates the table if it is missing (a stand-in for real migrations).</summary>
    public static void EnsureTable(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Execute("""
            CREATE TABLE IF NOT EXISTS Loans (
                Id                        INTEGER PRIMARY KEY AUTOINCREMENT,
                ProductId                 INTEGER NOT NULL,
                BorrowerId                INTEGER NOT NULL,
                BranchId                  INTEGER NOT NULL,
                LoanOfficerId             INTEGER NOT NULL,
                PrincipalAmount           TEXT    NOT NULL,  -- decimal as text: SQLite REAL would lose paise
                Currency                  TEXT    NOT NULL,
                AnnualInterestRatePercent TEXT    NOT NULL,
                InterestMethod            INTEGER NOT NULL,
                NumberOfInstallments      INTEGER NOT NULL,
                RepaymentFrequency        INTEGER NOT NULL,
                Purpose                   TEXT    NOT NULL,
                Status                    INTEGER NOT NULL,
                AppliedOn                 TEXT    NOT NULL,  -- yyyy-MM-dd
                ApprovedOn                TEXT    NULL,
                ApprovedBy                INTEGER NULL,
                RejectedOn                TEXT    NULL,
                RejectionReason           TEXT    NULL
            );
            """);
    }

    public async Task<Loan?> GetByIdAsync(LoanId id, CancellationToken ct)
    {
        await using var connection = new SqliteConnection(connectionString);

        // Parameters (@Id), never string concatenation: this is what prevents SQL injection.
        var row = await connection.QuerySingleOrDefaultAsync<LoanRow>(new CommandDefinition(
            "SELECT * FROM Loans WHERE Id = @Id", new { Id = id.Value }, cancellationToken: ct));

        return row is null ? null : ToDomain(row);
    }

    /// <summary>The single save method: INSERT for a new loan, UPDATE for an existing one.</summary>
    public async Task SaveAsync(Loan loan, CancellationToken ct)
    {
        if (loan.Installments.Count > 0)
            throw new NotSupportedException("This example stores the loan header only, not installments.");

        var row = ToRow(loan);
        await using var connection = new SqliteConnection(connectionString);

        if (loan.Id.Value == 0)
        {
            const string insert = """
                INSERT INTO Loans (ProductId, BorrowerId, BranchId, LoanOfficerId, PrincipalAmount, Currency,
                                   AnnualInterestRatePercent, InterestMethod, NumberOfInstallments,
                                   RepaymentFrequency, Purpose, Status, AppliedOn, ApprovedOn, ApprovedBy,
                                   RejectedOn, RejectionReason)
                VALUES (@ProductId, @BorrowerId, @BranchId, @LoanOfficerId, @PrincipalAmount, @Currency,
                        @AnnualInterestRatePercent, @InterestMethod, @NumberOfInstallments,
                        @RepaymentFrequency, @Purpose, @Status, @AppliedOn, @ApprovedOn, @ApprovedBy,
                        @RejectedOn, @RejectionReason);
                SELECT last_insert_rowid();
                """;

            var newId = await connection.ExecuteScalarAsync<long>(new CommandDefinition(insert, row, cancellationToken: ct));
            loan.AssignId(new LoanId(checked((int)newId)));   // the domain object now knows its identity
        }
        else
        {
            // Only the columns that can change after the application are updated.
            const string update = """
                UPDATE Loans
                SET Status = @Status, ApprovedOn = @ApprovedOn, ApprovedBy = @ApprovedBy,
                    RejectedOn = @RejectedOn, RejectionReason = @RejectionReason
                WHERE Id = @Id;
                """;

            var affected = await connection.ExecuteAsync(new CommandDefinition(update, row, cancellationToken: ct));
            if (affected == 0) throw new InvalidOperationException($"Loan {loan.Id} does not exist.");
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Mapping: the only place that knows both the domain shape and the table shape
    // ---------------------------------------------------------------------------------------------

    private static LoanRow ToRow(Loan loan) => new()
    {
        Id = loan.Id.Value,
        ProductId = loan.ProductId.Value,
        BorrowerId = loan.BorrowerId.Value,
        BranchId = loan.BranchId.Value,
        LoanOfficerId = loan.LoanOfficerId.Value,
        PrincipalAmount = loan.Principal.Amount.ToString(Invariant),
        Currency = loan.Principal.Currency,
        AnnualInterestRatePercent = loan.Rate.AnnualPercent.ToString(Invariant),
        InterestMethod = (long)loan.InterestMethod,
        NumberOfInstallments = loan.Term.NumberOfInstallments,
        RepaymentFrequency = (long)loan.Term.Frequency,
        Purpose = loan.Purpose.Description,
        Status = (long)loan.Status,
        AppliedOn = loan.AppliedOn.ToString(DateFormat, Invariant),
        ApprovedOn = loan.ApprovedOn?.ToString(DateFormat, Invariant),
        ApprovedBy = loan.ApprovedBy?.Value,
        RejectedOn = loan.RejectedOn?.ToString(DateFormat, Invariant),
        RejectionReason = loan.RejectionReason,
    };

    private static Loan ToDomain(LoanRow row) => Loan.Rehydrate(
        id: new LoanId(checked((int)row.Id)),
        productId: new LoanProductId(checked((int)row.ProductId)),
        borrowerId: new BorrowerId(checked((int)row.BorrowerId)),
        branchId: new BranchId(checked((int)row.BranchId)),
        loanOfficerId: new StaffId(checked((int)row.LoanOfficerId)),
        principal: Money.Of(decimal.Parse(row.PrincipalAmount, Invariant), row.Currency),
        rate: new InterestRate(decimal.Parse(row.AnnualInterestRatePercent, Invariant)),
        interestMethod: (InterestMethod)row.InterestMethod,
        term: new LoanTerm(checked((int)row.NumberOfInstallments), (RepaymentFrequency)row.RepaymentFrequency),
        purpose: new LoanPurpose(row.Purpose),
        status: (LoanStatus)row.Status,
        appliedOn: ParseDate(row.AppliedOn),
        approvedOn: row.ApprovedOn is null ? null : ParseDate(row.ApprovedOn),
        approvedBy: row.ApprovedBy is null ? null : new StaffId(checked((int)row.ApprovedBy.Value)),
        rejectedOn: row.RejectedOn is null ? null : ParseDate(row.RejectedOn),
        rejectionReason: row.RejectionReason);

    private static DateOnly ParseDate(string value) => DateOnly.ParseExact(value, DateFormat, Invariant);

    /// <summary>
    /// The table shape: one property per column, using the types SQLite returns (INTEGER is long, TEXT is string).
    /// Private to the adapter, so nothing outside Infrastructure ever sees it.
    /// </summary>
    private sealed class LoanRow
    {
        public long Id { get; set; }
        public long ProductId { get; set; }
        public long BorrowerId { get; set; }
        public long BranchId { get; set; }
        public long LoanOfficerId { get; set; }
        public string PrincipalAmount { get; set; } = "";
        public string Currency { get; set; } = "";
        public string AnnualInterestRatePercent { get; set; } = "";
        public long InterestMethod { get; set; }
        public long NumberOfInstallments { get; set; }
        public long RepaymentFrequency { get; set; }
        public string Purpose { get; set; } = "";
        public long Status { get; set; }
        public string AppliedOn { get; set; } = "";
        public string? ApprovedOn { get; set; }
        public long? ApprovedBy { get; set; }
        public string? RejectedOn { get; set; }
        public string? RejectionReason { get; set; }
    }
}
