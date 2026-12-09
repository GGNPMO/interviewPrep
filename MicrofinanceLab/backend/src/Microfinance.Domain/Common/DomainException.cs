namespace Microfinance.Domain.Common;

/// <summary>
/// Thrown when a business rule is broken, e.g. "a loan must be approved before it is disbursed".
/// </summary>
/// <remarks>
/// WHY a dedicated type: callers (the API layer) can tell "the user asked for something the business
/// doesn't allow" (return 400/409 with the message) apart from a real bug (500).
/// Lesson 04 compares this with the Result pattern.
/// </remarks>
public sealed class DomainException(string message) : Exception(message);
