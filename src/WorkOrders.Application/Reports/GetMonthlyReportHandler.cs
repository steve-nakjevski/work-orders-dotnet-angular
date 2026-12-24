namespace WorkOrders.Application.Reports;

/// <summary>
/// Turns the month into two moments and hands them to the query. A month runs from midnight
/// at the company on its first day to midnight on the first day of the next month.
/// </summary>
public sealed class GetMonthlyReportHandler(IMonthlyReportQuery query, CompanyTime companyTime)
{
    public async Task<MonthlyReportResponse> HandleAsync(MonthlyReportRequest request, CancellationToken cancellationToken)
    {
        var today = companyTime.Today;
        var firstDay = new DateOnly(request.Year ?? today.Year, request.Month ?? today.Month, 1);

        var rows = await query.RunAsync(
            companyTime.StartOf(firstDay),
            companyTime.StartOf(firstDay.AddMonths(1)),
            companyTime.ZoneName,
            cancellationToken);

        return new MonthlyReportResponse(firstDay.Year, firstDay.Month, rows);
    }
}
