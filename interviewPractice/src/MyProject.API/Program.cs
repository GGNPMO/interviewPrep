using System.Text.Json.Serialization;
using MyProject.Application.Loans;
using MyProject.Domain.Common;
using MyProject.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// ---- Composition root: the ONLY place that knows which adapter implements which port ----
var connectionString = builder.Configuration.GetConnectionString("Loans")
    ?? throw new InvalidOperationException("Connection string 'Loans' is missing.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ILoanRepository>(new LoanRepository(connectionString));  // swap for EF/SQL Server here only
builder.Services.AddScoped<LoanService>();

var app = builder.Build();

LoanRepository.EnsureTable(connectionString);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// A broken business rule is the client's mistake: turn DomainException into a 400 ProblemDetails.
// The domain only says WHAT went wrong; the API decides it is HTTP 400.
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (DomainException ex)
    {
        context.Response.StatusCode = ex.StatusCode;
        await context.Response.WriteAsJsonAsync(new { title = "Business rule violated", status = ex.StatusCode, detail = ex.Message });
    }
});

// SAVE (insert): apply for a loan.
app.MapPost("/loans", async (ApplyForLoan command, LoanService service, CancellationToken ct) =>
{
    var id = await service.ApplyAsync(command, ct);
    return Results.Created($"/loans/{id.Value}", new { id = id.Value });
});

// UPDATE: approve an existing loan.
app.MapPost("/loans/{id:int}/approve", async (int id, ApproveLoan body, LoanService service, CancellationToken ct) =>
    await service.ApproveAsync(id, body.ApprovedBy, ct) ? Results.NoContent() : Results.NotFound());

// Read back, to see what was stored. The domain object is mapped to a plain response shape.
app.MapGet("/loans/{id:int}", async (int id, LoanService service, CancellationToken ct) =>
    await service.GetAsync(id, ct) is { } loan
        ? Results.Ok(new
        {
            id = loan.Id.Value,
            borrowerId = loan.BorrowerId.Value,
            loanOfficerId = loan.LoanOfficerId.Value,
            principal = loan.Principal.Amount,
            currency = loan.Principal.Currency,
            annualInterestRate = loan.Rate.AnnualPercent,
            installments = loan.Term.NumberOfInstallments,
            frequency = loan.Term.Frequency,
            purpose = loan.Purpose.Description,
            status = loan.Status,
            appliedOn = loan.AppliedOn,
            approvedOn = loan.ApprovedOn,
            approvedBy = loan.ApprovedBy?.Value,
        })
        : Results.NotFound());

app.Run();

internal sealed record ApproveLoan(int ApprovedBy);
