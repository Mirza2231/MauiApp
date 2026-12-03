namespace OrientAnalyticApp.Services;

public interface IRopReportService
{
    Task<RopReportResult> LoadRopReportAsync(string ropDocNo, CancellationToken ct = default);
}