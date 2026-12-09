using Microfinance.Domain.Borrowers;
using Microfinance.Domain.Common;
using Microfinance.Domain.Loans;

namespace Microfinance.Domain.Tests;

/// <summary>
/// The tests read like the business rules. Each test name is a sentence a loan officer would agree with.
/// </summary>
public class LoanTests
{
    private static readonly DateOnly AppliedOn = new(2027, 1, 10);
    private static readonly DateOnly DisbursedOn = new(2027, 1, 15);

    private static Money Inr(decimal amount) => Money.Of(amount, "INR");

    // 12,000 INR at 24% flat for 12 months → interest 2,880 → total 14,880 → 12 × 1,240.
    private static Loan NewLoan(decimal principal = 12_000m, decimal rate = 24m, int months = 12) =>
        Loan.Apply(BorrowerId.New(), Inr(principal), rate, months, AppliedOn);

    private static Loan DisbursedLoan()
    {
        var loan = NewLoan();
        loan.Approve();
        loan.Disburse(DisbursedOn);
        return loan;
    }

    // --- Applying ---------------------------------------------------------------------------------

    [Fact]
    public void A_new_application_is_in_Applied_status_with_no_schedule_yet()
    {
        var loan = NewLoan();

        Assert.Equal(LoanStatus.Applied, loan.Status);
        Assert.Empty(loan.Installments);
        Assert.Equal(Inr(0), loan.OutstandingBalance);
    }

    [Theory]
    [InlineData(0, 24, 12)]       // nothing to lend
    [InlineData(5000, -1, 12)]    // negative rate
    [InlineData(5000, 61, 12)]    // rate above the cap
    [InlineData(5000, 24, 0)]     // no term
    [InlineData(5000, 24, 37)]    // term too long
    public void An_application_outside_the_limits_is_refused(decimal principal, decimal rate, int months) =>
        Assert.Throws<DomainException>(() => NewLoan(principal, rate, months));

    [Fact]
    public void A_loan_must_belong_to_a_borrower() =>
        Assert.Throws<DomainException>(() => Loan.Apply(default, Inr(1000), 24, 12, AppliedOn));

    // --- Approval and rejection -----------------------------------------------------------------

    [Fact]
    public void A_loan_cannot_be_disbursed_before_it_is_approved()
    {
        var loan = NewLoan();

        var ex = Assert.Throws<DomainException>(() => loan.Disburse(DisbursedOn));
        Assert.Contains("Applied", ex.Message);
    }

    [Fact]
    public void A_loan_cannot_be_approved_twice()
    {
        var loan = NewLoan();
        loan.Approve();

        Assert.Throws<DomainException>(loan.Approve);
    }

    [Fact]
    public void A_rejected_loan_keeps_the_reason_and_cannot_be_approved()
    {
        var loan = NewLoan();
        loan.Reject("  Insufficient repayment capacity ");

        Assert.Equal(LoanStatus.Rejected, loan.Status);
        Assert.Equal("Insufficient repayment capacity", loan.RejectionReason);
        Assert.Throws<DomainException>(loan.Approve);
    }

    [Fact]
    public void A_rejection_needs_a_reason() =>
        Assert.Throws<DomainException>(() => NewLoan().Reject(" "));

    // --- Disbursement and schedule ----------------------------------------------------------------

    [Fact]
    public void Disbursement_creates_a_monthly_flat_interest_schedule()
    {
        var loan = DisbursedLoan();

        Assert.Equal(LoanStatus.Disbursed, loan.Status);
        Assert.Equal(12, loan.Installments.Count);
        Assert.All(loan.Installments, i => Assert.Equal(Inr(1_240m), i.AmountDue));
        Assert.Equal(new DateOnly(2027, 2, 15), loan.Installments[0].DueDate);
        Assert.Equal(new DateOnly(2028, 1, 15), loan.Installments[^1].DueDate);
        Assert.Equal(Inr(14_880m), loan.TotalRepayable);
        Assert.Equal(Inr(14_880m), loan.OutstandingBalance);
    }

    [Fact]
    public void The_last_installment_absorbs_rounding_so_the_schedule_adds_up_exactly()
    {
        // 10,000 at 20% for 7 months → total 11,166.67 → 6 × 1,595.24 + 1 × 1,595.23
        var loan = NewLoan(10_000m, 20m, 7);
        loan.Approve();
        loan.Disburse(DisbursedOn);

        Assert.Equal(Inr(1_595.24m), loan.Installments[0].AmountDue);
        Assert.Equal(Inr(1_595.23m), loan.Installments[^1].AmountDue);
        Assert.Equal(Inr(11_166.67m), loan.TotalRepayable);
    }

    [Fact]
    public void The_schedule_cannot_be_modified_from_outside() =>
        Assert.IsNotType<List<Installment>>(DisbursedLoan().Installments);

    // --- Repayments -------------------------------------------------------------------------------

    [Fact]
    public void A_repayment_pays_the_oldest_installments_first_and_can_be_partial()
    {
        var loan = DisbursedLoan();

        loan.RecordRepayment(Inr(2_000m), new DateOnly(2027, 2, 14)); // 1,240 + 760

        Assert.True(loan.Installments[0].IsPaid);
        Assert.Equal(new DateOnly(2027, 2, 14), loan.Installments[0].PaidOn);
        Assert.False(loan.Installments[1].IsPaid);
        Assert.Equal(Inr(760m), loan.Installments[1].AmountPaid);
        Assert.Equal(Inr(12_880m), loan.OutstandingBalance);
    }

    [Fact]
    public void Paying_everything_closes_the_loan_and_further_repayments_are_refused()
    {
        var loan = DisbursedLoan();

        loan.RecordRepayment(Inr(14_880m), new DateOnly(2027, 6, 1));

        Assert.Equal(LoanStatus.Closed, loan.Status);
        Assert.All(loan.Installments, i => Assert.True(i.IsPaid));
        Assert.Throws<DomainException>(() => loan.RecordRepayment(Inr(1m), new DateOnly(2027, 6, 2)));
    }

    [Fact]
    public void Overpayment_is_refused_and_nothing_changes()
    {
        var loan = DisbursedLoan();

        Assert.Throws<DomainException>(() => loan.RecordRepayment(Inr(14_880.01m), DisbursedOn));
        Assert.Equal(Inr(14_880m), loan.OutstandingBalance);
    }

    [Fact]
    public void A_repayment_in_another_currency_is_refused() =>
        Assert.Throws<DomainException>(() => DisbursedLoan().RecordRepayment(Money.Of(100, "USD"), DisbursedOn));

    [Fact]
    public void A_repayment_cannot_be_dated_before_disbursement() =>
        Assert.Throws<DomainException>(() => DisbursedLoan().RecordRepayment(Inr(100m), DisbursedOn.AddDays(-1)));

    [Fact]
    public void Unpaid_installments_past_their_due_date_are_overdue()
    {
        var loan = DisbursedLoan();
        loan.RecordRepayment(Inr(1_240m), new DateOnly(2027, 2, 15)); // installment 1 on time

        var overdue = loan.OverdueInstallments(asOf: new DateOnly(2027, 4, 20));

        Assert.Equal([2, 3], overdue.Select(i => i.Number)); // due 15 Mar and 15 Apr
    }
}

public class MoneyTests
{
    [Fact]
    public void Money_with_the_same_value_is_equal() =>
        Assert.Equal(Money.Of(10.5m, "INR"), Money.Of(10.50m, "INR"));

    [Fact]
    public void Amounts_are_rounded_to_two_decimals() =>
        Assert.Equal(10.13m, Money.Of(10.125m, "INR").Amount);

    [Theory]
    [InlineData("inr")]
    [InlineData("RUPEE")]
    [InlineData("")]
    public void The_currency_must_be_a_three_letter_code(string currency) =>
        Assert.Throws<DomainException>(() => Money.Of(1, currency));

    [Fact]
    public void Money_cannot_be_negative() =>
        Assert.Throws<DomainException>(() => Money.Of(10, "INR") - Money.Of(10.01m, "INR"));

    [Fact]
    public void Different_currencies_cannot_be_added() =>
        Assert.Throws<DomainException>(() => Money.Of(1, "INR") + Money.Of(1, "USD"));

    [Fact]
    public void ToString_does_not_depend_on_the_computer_culture() =>
        Assert.Equal("1234.50 INR", Money.Of(1234.5m, "INR").ToString());
}
