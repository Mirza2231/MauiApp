using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class TravelReportResult
{
    public string TravelId { get; init; } = string.Empty;
    public TravelReportResponse Report { get; init; } = new();
    public string HtmlPreview { get; init; } = string.Empty;
}

public interface ITravelReportService
{
    Task<TravelReportResult> LoadTravelReportAsync(string travelId, CancellationToken ct = default);
}

public sealed class TravelReportService : ITravelReportService
{
    private const string ReportEndpointBase =
        "https://ep.orient-power.com:86/approval/ApprovalWorkFlow/TravelReport";

    private readonly HttpClient _httpClient;

    public TravelReportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<TravelReportResult> LoadTravelReportAsync(string travelId, CancellationToken ct = default)
    {
        string cleanId = (travelId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanId))
            throw new ArgumentException("Travel ID is required.", nameof(travelId));

        string url = $"{ReportEndpointBase}?TravelId={Uri.EscapeDataString(cleanId)}";
        TravelReportResponse? response = await _httpClient.GetFromJsonAsync<TravelReportResponse>(url, ct);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load Travel report data for {cleanId}.");

        string? logoDataUri = await TryLoadLogoDataUriAsync(ct);
        string html = BuildTravelReportHtml(cleanId, response, logoDataUri);

        return new TravelReportResult
        {
            TravelId = cleanId,
            Report = response,
            HtmlPreview = html
        };
    }

    private static string BuildTravelReportHtml(
        string travelId,
        TravelReportResponse data,
        string? logoDataUri)
    {
        List<TravelDataRow> travelRows = data.TravelData ?? new List<TravelDataRow>();
        List<TravelDestinationRow> destRows = (data.TravelDestinations ?? new List<TravelDestinationRow>())
            .OrderBy(d => d.Sequence ?? int.MaxValue)
            .ToList();
        List<TravelBudgetRow> budgetRows = data.TravelBudget ?? new List<TravelBudgetRow>();
        List<TravelCustomerInfoRow> customerRows = data.TravelCustomerInfo ?? new List<TravelCustomerInfoRow>();
        List<TravelWorkFlowRow> workflowRows = (data.TravelWorkFlow ?? new List<TravelWorkFlowRow>())
            .OrderBy(w => w.Sequence ?? int.MaxValue)
            .ToList();

        TravelDataRow header = travelRows.FirstOrDefault() ?? new TravelDataRow();

        string CleanText(string? v) =>
            string.IsNullOrWhiteSpace(v) ? string.Empty : WebUtility.HtmlDecode(v).Trim();

        string Enc(string? v) => WebUtility.HtmlEncode(CleanText(v));

        string Box(bool? flag) => flag == true ? "\u2611" : "\u2610";

        string FmtLongDate(DateTime? d) =>
            d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
                ? d.Value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)
                : string.Empty;

        string FmtNum2(decimal? val)
        {
            if (!val.HasValue) return string.Empty;
            decimal n = val.Value;
            string s = Math.Abs(n).ToString("#,0.00", CultureInfo.InvariantCulture);
            return n < 0 ? $"({s})" : s;
        }

        string noOfDays = travelRows.Count > 0
            ? travelRows.Max(r => r.NoOfDays ?? 0).ToString(CultureInfo.InvariantCulture)
            : (header.NoOfDays?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);

        // Customer rows (hidden when empty)
        string custTableClass = customerRows.Count == 0 ? "t s8 hidden" : "t s8";
        var custSb = new StringBuilder();
        foreach (TravelCustomerInfoRow c in customerRows)
        {
            custSb.AppendLine("<tr>");
            custSb.AppendLine($"  <td>{Enc(c.CustomerName)}</td>");
            custSb.AppendLine($"  <td>{Enc(c.TravellerName)}</td>");
            custSb.AppendLine($"  <td>{Enc(c.ContactNo)}</td>");
            custSb.AppendLine("</tr>");
        }

        // Destination rows
        var destSb = new StringBuilder();
        foreach (TravelDestinationRow d in destRows)
        {
            destSb.AppendLine("<tr>");
            destSb.AppendLine($"  <td>{(d.Sequence.HasValue ? d.Sequence.Value.ToString(CultureInfo.InvariantCulture) : string.Empty)}</td>");
            destSb.AppendLine($"  <td>{Enc(d.FromDestination)}</td>");
            destSb.AppendLine($"  <td>{Enc(d.ToDestination)}</td>");
            destSb.AppendLine($"  <td>{FmtLongDate(d.DepartureDate)}</td>");
            destSb.AppendLine($"  <td>{Enc(d.DepartureTime)}</td>");
            destSb.AppendLine($"  <td>{FmtLongDate(d.ReturnDate)}</td>");
            destSb.AppendLine($"  <td>{Enc(d.ReturnTime)}</td>");
            destSb.AppendLine("</tr>");
        }

        // Budget rows (falls back to header budget fields if Traveldata_Budget is empty)
        var budgetSb = new StringBuilder();
        if (budgetRows.Count > 0)
        {
            foreach (TravelBudgetRow b in budgetRows)
            {
                budgetSb.AppendLine("<tr>");
                budgetSb.AppendLine($"  <td>{FmtNum2(b.DeptBudget)}</td>");
                budgetSb.AppendLine($"  <td>{FmtNum2(b.DeptBudgetConsume)}</td>");
                budgetSb.AppendLine($"  <td>{FmtNum2(b.DeptBudgetAvail)}</td>");
                budgetSb.AppendLine($"  <td>{FmtNum2(b.RemainingBudget)}</td>");
                budgetSb.AppendLine("</tr>");
            }
        }
        else if (travelRows.Count > 0)
        {
            budgetSb.AppendLine("<tr>");
            budgetSb.AppendLine($"  <td>{FmtNum2(header.DeptBudget)}</td>");
            budgetSb.AppendLine($"  <td>{FmtNum2(header.DeptBudgetConsume)}</td>");
            budgetSb.AppendLine($"  <td>{FmtNum2(header.DeptBudgetAvail)}</td>");
            budgetSb.AppendLine($"  <td>{FmtNum2(header.RemainingBudget)}</td>");
            budgetSb.AppendLine("</tr>");
        }

        // Expense rows + totals
        var expSb = new StringBuilder();
        decimal sumEstimated = 0m;
        decimal sumActual = 0m;

        foreach (TravelDataRow row in travelRows)
        {
            decimal est = row.EstimatedCost ?? 0m;
            decimal act = row.ActualCostInLocal ?? 0m;
            sumEstimated += est;
            sumActual += act;

            expSb.AppendLine("<tr>");
            expSb.AppendLine($"  <td>{Enc(row.Expenses)}</td>");
            expSb.AppendLine($"  <td>{Box(row.Project)}</td>");
            expSb.AppendLine($"  <td>{Box(row.Department)}</td>");
            expSb.AppendLine($"  <td>{Box(row.Employee)}</td>");
            expSb.AppendLine($"  <td>{Box(row.Other)}</td>");
            expSb.AppendLine($"  <td>{FmtNum2(row.EstimatedCost)}</td>");
            expSb.AppendLine($"  <td>{FmtNum2(row.ActualCostInLocal)}</td>");
            expSb.AppendLine("</tr>");
        }

        decimal sumAdvance = budgetRows.Count > 0
            ? budgetRows.Sum(b => b.AdvanceAmountPkr ?? 0m)
            : (header.AdvanceAmountPkr ?? 0m);

        decimal sumTotalActual = budgetRows.Count > 0
            ? budgetRows.Sum(b => b.TotalActual ?? 0m)
            : sumActual;

        // Workflow rows
        var wfSb = new StringBuilder();
        foreach (TravelWorkFlowRow wf in workflowRows)
        {
            wfSb.AppendLine("<tr>");
            wfSb.AppendLine($"  <td>{Enc(wf.EmpName)}</td>");
            wfSb.AppendLine($"  <td>{Enc(wf.DeligationEmpName)}</td>");
            wfSb.AppendLine($"  <td>{Enc(wf.Email)}</td>");
            wfSb.AppendLine($"  <td>{Enc(wf.Status)}</td>");
            wfSb.AppendLine($"  <td>{Enc(wf.Remarks)}</td>");
            wfSb.AppendLine($"  <td>{Enc(wf.DecisionApprovalName)}</td>");
            wfSb.AppendLine($"  <td>{(wf.ReminderCount.HasValue ? wf.ReminderCount.Value.ToString(CultureInfo.InvariantCulture) : string.Empty)}</td>");
            wfSb.AppendLine("</tr>");
        }

        string logoHtml = !string.IsNullOrWhiteSpace(logoDataUri)
            ? $"<img src='{logoDataUri}' alt='OES Logo' style='position:absolute;left:0;top:0;width:0.54in;height:0.4in;object-fit:contain;' />"
            : "<div class='logo-ph'>LOGO</div>";

        string resolvedRequestNo = !string.IsNullOrWhiteSpace(header.RequestNo)
            ? header.RequestNo.Trim()
            : travelId;

        string execDate = DateTime.Now.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <title>Employee Travel Authorization Form</title>
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <style>
          @page { size: letter portrait; margin: 0.6in 1in; }
          *, *::before, *::after { box-sizing: border-box; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
          :root { --brown: brown; --grey: lightgrey; }
          body { margin:0; background:#e5e5e5; font-family: Arial, Helvetica, sans-serif; font-size:8pt; color:#000; }
          .page { width:8.5in; min-height:11in; margin:0.2in auto; background:#fff; padding:0.6in 1.08in; }
          @media print { body{background:#fff;} .page{margin:0;padding:0;width:auto;min-height:0;} }

          .wrap { width:6.34in; margin:0 auto; }

          .page-header { position:relative; height:0.4in; margin-bottom:0.05in; }
          .logo-ph { position:absolute; left:0; top:0; width:0.54in; height:0.4in; border:1px dashed #999; color:#999; font-size:6pt;
                     display:flex; align-items:center; justify-content:center; }
          .report-title { text-align:center; font-size:12pt; font-weight:bold; color:var(--brown); padding-top:0.1in; }
          .page-footer { text-align:right; font-weight:bold; color:var(--brown); font-size:10pt; margin-top:0.2in; }

          .form-title { text-align:center; font-size:12pt; font-weight:bold; margin:0.05in 0 0.06in; }

          .brown-bg { background:var(--brown); color:#fff; font-weight:bold; }

          .grid { border-collapse:separate; border-spacing:0.03in 0.03in; width:6.4in; margin-left:-0.03in; table-layout:fixed; }
          .grid td { border:1px solid #000; height:0.375in; vertical-align:middle; padding:2pt; }
          .grid td.l { background:var(--brown); color:#fff; font-size:7pt; font-weight:bold; text-align:center; }
          .grid td.v { font-size:6pt; color:var(--brown); text-align:left; }
          .grid td.blank { border:none; }

          .just-bar { font-size:8pt; width:4.99in; padding:2pt; height:0.375in; margin-top:0.05in; }
          .just-box { font-size:8pt; font-weight:bold; color:var(--brown); border:1px solid #000; width:4.99in; min-height:0.37in; padding:2pt; }

          table.t { border-collapse:collapse; width:100%; table-layout:fixed; margin-top:0.06in; }
          .t td, .t th { border:1px solid var(--grey); padding:2pt; vertical-align:middle; text-align:center; overflow-wrap:anywhere; }
          .t th { background:var(--brown); color:#fff; font-weight:bold; }
          .t td { color:var(--brown); font-weight:bold; }
          .t.s7 th, .t.s7 td { font-size:7pt; }
          .t.s8 th, .t.s8 td { font-size:8pt; }
          .t.s6 td { font-size:6pt; }
          .t thead { display:table-header-group; }
          .t tr { page-break-inside:avoid; }
          .t td.tot { text-align:center; }

          .summary { width:6.34in; margin-top:0.08in; }
          .summary div { display:flex; justify-content:flex-end; color:var(--brown); font-weight:bold; font-size:8pt; }
          .summary span { display:inline-block; width:0.91in; text-align:center; padding:2pt; }
          .summary span.n { width:0.9in; }

          .cert-bar { font-size:8pt; padding:2pt; height:0.24in; margin-top:0.12in; }
          .cert-text { font-size:8pt; font-weight:bold; color:var(--brown); padding:2pt; min-height:0.33in; }
          .hidden { display:none; }
        </style>
        </head>
        <body>
        <div class="page">

          <div class="page-header">
            {{logoHtml}}
            <div class="report-title">Orient Energy Systems (Pvt.) Ltd.</div>
          </div>

          <div class="wrap">
            <div class="form-title">Employee Travel Authorization Form</div>

            <table class="grid">
              <colgroup><col style="width:0.84in"><col style="width:1.28in"><col style="width:0.84in"><col style="width:1.23in"><col style="width:0.84in"><col style="width:1.21in"></colgroup>
              <tr>
                <td class="l">Employee Name</td><td class="v">{{Enc(header.EmpName)}}</td>
                <td class="l">Emp Id</td><td class="v">{{Enc(header.EmpId)}}</td>
                <td class="l">Request No</td><td class="v">{{Enc(resolvedRequestNo)}}</td>
              </tr>
              <tr>
                <td class="l">Designation</td><td class="v">{{Enc(header.Designation)}}</td>
                <td class="l">Region</td><td class="v">{{Enc(header.Region)}}</td>
                <td class="l">No Of Days</td><td class="v">{{noOfDays}}</td>
              </tr>
              <tr>
                <td class="l">Department</td><td class="v">{{Enc(header.DepartmentName)}}</td>
                <td class="l">Grade</td><td class="v">{{Enc(header.Grade)}}</td>
                <td class="l">Charge To Dept</td><td class="v">{{Enc(header.ProjDept)}}</td>
              </tr>
              <tr>
                <td class="l">Business<br>Purpose</td><td class="v">{{Enc(header.BusinessPurpose)}}</td>
                <td class="l">Application Type</td><td class="v">{{Enc(header.ApplicationType)}}</td>
                <td class="blank"></td><td class="blank"></td>
              </tr>
            </table>

            <div class="brown-bg just-bar">TRAVEL ITINERARY AND JUSTIFICATION (Statement of purpose must include anticipated benefit to Orient):</div>
            <div class="just-box">{{Enc(header.TravelJustification)}}</div>

            <table class="{{custTableClass}}" style="margin-top:0.1in">
              <colgroup><col style="width:37.3%"><col style="width:38.4%"><col style="width:24.3%"></colgroup>
              <thead><tr><th>Customer Name</th><th>Traveller Name</th><th>Contact No</th></tr></thead>
              <tbody>{{custSb}}</tbody>
            </table>

            <table class="t s7">
              <colgroup><col style="width:8.9%"><col style="width:16.2%"><col style="width:16.2%"><col style="width:14.7%"><col style="width:14.7%"><col style="width:14.7%"><col style="width:14.7%"></colgroup>
              <thead><tr><th>Sequence</th><th>From Destination</th><th>To Destination</th><th>Departure Date</th><th>Departure Time</th><th>Return Date</th><th>Return Time</th></tr></thead>
              <tbody>{{destSb}}</tbody>
            </table>

            <table class="t s8" style="margin-top:0.12in">
              <colgroup><col style="width:21.8%"><col style="width:21.8%"><col style="width:34.6%"><col style="width:21.8%"></colgroup>
              <thead><tr><th>Dept Budget</th><th>Budget Utilized</th><th>Dept. Expense</th><th>Remaining Budget</th></tr></thead>
              <tbody>{{budgetSb}}</tbody>
            </table>

            <table class="t s7" style="margin-top:0.12in">
              <colgroup><col style="width:14.3%"><col style="width:14.3%"><col style="width:14.3%"><col style="width:14.3%"><col style="width:14.3%"><col style="width:14.3%"><col style="width:14%"></colgroup>
              <thead><tr><th style="font-size:8pt">Expenses</th><th style="font-size:8pt">Project</th><th style="font-size:8pt">Department</th><th style="font-size:8pt">Employee</th><th style="font-size:8pt">Other</th><th style="font-size:8pt">Estimated Cost(PKR)</th><th style="font-size:8pt">Actual Cost<br>(PKR)</th></tr></thead>
              <tbody>{{expSb}}</tbody>
              <tfoot><tr><td colspan="5">Total</td><td>{{FmtNum2(sumEstimated)}}</td><td>{{FmtNum2(sumActual)}}</td></tr></tfoot>
            </table>

            <div class="summary">
              <div><span>Advance</span><span class="n">{{FmtNum2(sumAdvance)}}</span></div>
              <div><span>Actual Expense</span><span class="n">{{FmtNum2(sumTotalActual)}}</span></div>
            </div>

            <div class="brown-bg cert-bar">Employee Certification:</div>
            <div class="cert-text">I certify that requested travel is appropriate and necessary for conducting company business, and agree to comply with its travel and lodging policies.</div>

            <table class="t s6" style="margin-top:0.1in">
              <colgroup><col style="width:16.6%"><col style="width:12.3%"><col style="width:18.9%"><col style="width:9.6%"><col style="width:15.5%"><col style="width:15.5%"><col style="width:11.5%"></colgroup>
              <thead>
                <tr><th colspan="7" style="font-size:8pt">Work Flow Approval Hierarchy</th></tr>
                <tr style="height:0.33in"><th style="font-size:7pt">Reporting</th><th style="font-size:7pt">Delegated Person</th><th style="font-size:7pt">Email</th><th style="font-size:7pt">Status</th><th style="font-size:7pt">Remarks</th><th style="font-size:7pt">Decision Approval Name</th><th style="font-size:7pt">Reminder</th></tr>
              </thead>
              <tbody>{{wfSb}}</tbody>
            </table>

            <div class="page-footer">{{WebUtility.HtmlEncode(execDate)}}</div>
          </div>
        </div>
        </body>
        </html>
        """;
    }

    private static async Task<string?> TryLoadLogoDataUriAsync(CancellationToken ct)
    {
        string[] imageFileNames =
        {
            "oes_logo.png",
            "oes_logo.jpg",
            "oes_logo.jpeg",
            "logo.png",
            "logo.jpg",
            "logo.jpeg"
        };

        foreach (string fileName in imageFileNames)
        {
            try
            {
                string diskPath = Path.Combine(AppContext.BaseDirectory, "Resources", "Images", fileName);
                if (File.Exists(diskPath))
                {
                    byte[] bytes = await File.ReadAllBytesAsync(diskPath, ct);
                    string mime = Path.GetExtension(fileName).ToLowerInvariant() is ".jpg" or ".jpeg"
                        ? "image/jpeg"
                        : "image/png";
                    return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
                }
            }
            catch
            {
                // Try next
            }
        }

#if ANDROID
        foreach (string fileName in imageFileNames)
        {
            string resourceName = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(resourceName))
                continue;

            try
            {
                var context = Platform.CurrentActivity ?? Android.App.Application.Context;
                int resId = context.Resources?.GetIdentifier(resourceName, "drawable", context.PackageName) ?? 0;
                if (resId == 0)
                    continue;

                using var drawable = AndroidX.Core.Content.ContextCompat.GetDrawable(context, resId);
                if (drawable is null)
                    continue;

                int width = drawable.IntrinsicWidth > 0 ? drawable.IntrinsicWidth : 120;
                int height = drawable.IntrinsicHeight > 0 ? drawable.IntrinsicHeight : 120;

                using var bitmap = Android.Graphics.Bitmap.CreateBitmap(width, height, Android.Graphics.Bitmap.Config.Argb8888!);
                using var canvas = new Android.Graphics.Canvas(bitmap);
                drawable.SetBounds(0, 0, canvas.Width, canvas.Height);
                drawable.Draw(canvas);

                using var ms = new MemoryStream();
                await bitmap.CompressAsync(Android.Graphics.Bitmap.CompressFormat.Png!, 90, ms);
                byte[] bytes = ms.ToArray();
                if (bytes.Length > 0)
                    return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
            }
            catch
            {
                // Try next
            }
        }
#endif

        return null;
    }
}