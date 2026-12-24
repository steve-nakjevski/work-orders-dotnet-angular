using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.Reports;

/// <summary>The query string of the report. Year and month come together or not at all.</summary>
public sealed record MonthlyReportRequest(int? Year, int? Month) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate()
    {
        var rules = new Rules();
        if (Year is null && Month is null)
        {
            return rules.Errors;
        }

        return rules
            .Required("year", Year)
            .Required("month", Month)
            .Range("year", Year ?? Limits.YearMin, Limits.YearMin, Limits.YearMax)
            .Range("month", Month ?? 1, 1, 12)
            .Errors;
    }
}
