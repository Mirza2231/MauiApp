using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class TravelReportResult
{
    public string TravelId { get; init; } = string.Empty;
    public bool FoundRdlcFile { get; init; }
    public List<string> RdlcFields { get; init; } = new();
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
        var response = await _httpClient.GetFromJsonAsync<TravelReportResponse>(url, ct);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load Travel report data for {cleanId}.");

        var (foundRdlc, rdlcFields, logoDataUri) = await TryReadTravelRdlcAsync(ct);
        string html = BuildTravelReportHtml(cleanId, response, foundRdlc, rdlcFields, logoDataUri);

        return new TravelReportResult
        {
            TravelId = cleanId,
            FoundRdlcFile = foundRdlc,
            RdlcFields = rdlcFields,
            Report = response,
            HtmlPreview = html
        };
    }

    private static async Task<(bool Found, List<string> Fields, string? LogoDataUri)> TryReadTravelRdlcAsync(CancellationToken ct)
    {
        string[] candidatePaths = { "Reports/Travel.rdlc", "Reports/TRAVEL.rdlc" };
        var fields = new List<string>();

        foreach (string path in candidatePaths)
        {
            try
            {
                using Stream stream = await FileSystem.OpenAppPackageFileAsync(path);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string xml = await reader.ReadToEndAsync(ct);

                var doc = XDocument.Parse(xml);
                XNamespace? ns = doc.Root?.Name.Namespace;
                string? logoDataUri = null;

                if (ns is not null)
                {
                    foreach (var field in doc.Descendants(ns + "Field"))
                    {
                        string? name = field.Attribute("Name")?.Value;
                        if (!string.IsNullOrWhiteSpace(name))
                            fields.Add(name);
                    }

                    var emb = doc.Descendants(ns + "EmbeddedImage")
                        .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, "LOGO", StringComparison.OrdinalIgnoreCase))
                        ?? doc.Descendants(ns + "EmbeddedImage")
                        .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, "OESLogo", StringComparison.OrdinalIgnoreCase));

                    if (emb is not null)
                    {
                        string mimeType = emb.Element(ns + "MIMEType")?.Value?.Trim();
                        if (string.IsNullOrWhiteSpace(mimeType))
                            mimeType = "image/jpeg";

                        string rawBase64 = emb.Element(ns + "ImageData")?.Value ?? string.Empty;
                        string cleanBase64 = new string(rawBase64.Where(c => !char.IsWhiteSpace(c)).ToArray());

                        if (!string.IsNullOrWhiteSpace(cleanBase64))
                        {
                            byte[] imgBytes = Convert.FromBase64String(cleanBase64);
                            if (imgBytes.Length > 0)
                            {
                                logoDataUri = $"data:{mimeType};base64,{Convert.ToBase64String(imgBytes)}";
                            }
                        }
                    }
                }

                return (true, fields, logoDataUri);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TravelReportService] RDLC read failed for '{path}': {ex.Message}");
            }
        }

        return (false, fields, null);
    }

    private static string BuildTravelReportHtml(
        string travelId,
        TravelReportResponse data,
        bool foundRdlc,
        List<string> rdlcFields,
        string? logoDataUri)
    {
        var travelRows = data.TravelData ?? new List<TravelDataRow>();
        var destRows = (data.TravelDestinations ?? new List<TravelDestinationRow>())
            .OrderBy(d => d.Sequence ?? int.MaxValue)
            .ToList();
        var budgetRow = data.TravelBudget?.FirstOrDefault() ?? new TravelBudgetRow();
        var customerRows = data.TravelCustomerInfo ?? new List<TravelCustomerInfoRow>();
        var workflowRows = (data.TravelWorkFlow ?? new List<TravelWorkFlowRow>())
            .OrderBy(w => w.Sequence ?? int.MaxValue)
            .ToList();

        var header = travelRows.FirstOrDefault() ?? new TravelDataRow();

        string CleanText(string? v) =>
            string.IsNullOrWhiteSpace(v) ? "-" : WebUtility.HtmlDecode(v).Trim();

        string Enc(string? v) => WebUtility.HtmlEncode(CleanText(v));

        string CheckMark(bool? flag) => flag == true ? "☑" : "☐";

        string FmtDate(DateTime? d) =>
            d.HasValue && d.Value.Year > 1900 ? d.Value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) : "-";

        string FmtTime(string? timeStr)
        {
            if (string.IsNullOrWhiteSpace(timeStr))
                return "-";
            if (DateTime.TryParse(timeStr.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
                return dt.ToString("hh:mm tt", CultureInfo.InvariantCulture);
            return WebUtility.HtmlEncode(timeStr.Trim());
        }

        string FmtMoney(decimal? val) =>
            (val ?? 0m).ToString("#,0.00;(#,0.00);0.00", CultureInfo.InvariantCulture);

        int maxDays = travelRows.Count > 0
            ? travelRows.Max(r => r.NoOfDays ?? 0)
            : (header.NoOfDays ?? 0);

        string customerSectionHtml = string.Empty;
        if (customerRows.Count > 0)
        {
            var custSb = new StringBuilder();
            foreach (var c in customerRows)
            {
                custSb.Append($@"
                    <tr>
                        <td class='val-brown center'>{Enc(c.CustomerName)}</td>
                        <td class='val-brown center'>{Enc(c.TravellerName)}</td>
                        <td class='val-brown center'>{Enc(c.ContactNo)}</td>
                    </tr>");
            }

            customerSectionHtml = $@"
                <table class='mt-8'>
                  <thead>
                    <tr>
                      <th class='hdr-brown'>Customer Name</th>
                      <th class='hdr-brown'>Traveller Name</th>
                      <th class='hdr-brown'>Contact No</th>
                    </tr>
                  </thead>
                  <tbody>{custSb}</tbody>
                </table>";
        }

        var destSb = new StringBuilder();
        foreach (var d in destRows)
        {
            destSb.Append($@"
                <tr>
                    <td class='val-brown center'>{(d.Sequence.HasValue ? d.Sequence.Value.ToString(CultureInfo.InvariantCulture) : "-")}</td>
                    <td class='val-brown center'>{Enc(d.FromDestination)}</td>
                    <td class='val-brown center'>{Enc(d.ToDestination)}</td>
                    <td class='val-brown center'>{FmtDate(d.DepartureDate)}</td>
                    <td class='val-brown center'>{FmtTime(d.DepartureTime)}</td>
                    <td class='val-brown center'>{FmtDate(d.ReturnDate)}</td>
                    <td class='val-brown center'>{FmtTime(d.ReturnTime)}</td>
                </tr>");
        }

        if (destRows.Count == 0)
        {
            destSb.Append("<tr><td colspan='7' class='center muted'>No destination rows returned.</td></tr>");
        }

        decimal deptBudget = budgetRow.DeptBudget ?? header.DeptBudget ?? 0m;
        decimal budgetUtilized = budgetRow.DeptBudgetConsume ?? header.DeptBudgetConsume ?? 0m;
        decimal deptBudgetAvail = budgetRow.DeptBudgetAvail ?? header.DeptBudgetAvail ?? 0m;
        decimal remainingBudget = budgetRow.RemainingBudget ?? header.RemainingBudget ?? 0m;
        decimal advancePkr = budgetRow.AdvanceAmountPkr ?? header.AdvanceAmountPkr ?? 0m;
        decimal totalActual = budgetRow.TotalActual ?? travelRows.Sum(r => r.ActualCostInLocal ?? 0m);

        var expSb = new StringBuilder();
        decimal sumEstimated = 0m;
        decimal sumActual = 0m;

        foreach (var row in travelRows)
        {
            decimal est = row.EstimatedCost ?? 0m;
            decimal act = row.ActualCostInLocal ?? 0m;
            sumEstimated += est;
            sumActual += act;

            expSb.Append($@"
                <tr>
                    <td class='val-brown center'>{Enc(row.Expenses)}</td>
                    <td class='val-brown center'>{CheckMark(row.Project)}</td>
                    <td class='val-brown center'>{CheckMark(row.Department)}</td>
                    <td class='val-brown center'>{CheckMark(row.Employee)}</td>
                    <td class='val-brown center'>{CheckMark(row.Other)}</td>
                    <td class='val-brown center'>{FmtMoney(est)}</td>
                    <td class='val-brown center'>{FmtMoney(act)}</td>
                </tr>");
        }

        if (travelRows.Count == 0)
        {
            expSb.Append("<tr><td colspan='7' class='center muted'>No expense rows returned.</td></tr>");
        }

        var wfSb = new StringBuilder();
        foreach (var wf in workflowRows)
        {
            wfSb.Append($@"
                <tr>
                    <td class='val-brown center'>{Enc(wf.EmpName)}</td>
                    <td class='val-brown center'>{Enc(wf.DeligationEmpName)}</td>
                    <td class='val-brown center'>{Enc(wf.Email)}</td>
                    <td class='val-brown center'>{Enc(wf.Status)}</td>
                    <td class='val-brown center'>{Enc(wf.Remarks)}</td>
                    <td class='val-brown center'>{Enc(wf.DecisionApprovalName)}</td>
                    <td class='val-brown center'>{(wf.ReminderCount.HasValue ? wf.ReminderCount.Value.ToString(CultureInfo.InvariantCulture) : "0")}</td>
                </tr>");
        }

        if (workflowRows.Count == 0)
        {
            wfSb.Append("<tr><td colspan='7' class='center muted'>No workflow steps returned.</td></tr>");
        }

        string logoHtml = string.IsNullOrWhiteSpace(logoDataUri)
            ? string.Empty
            : $"<img src='{logoDataUri}' alt='Logo' style='height:38px;width:auto;display:inline-block;vertical-align:middle;margin-right:8px;' onerror=\"this.style.display='none'\" />";

        string schemaInfo = foundRdlc
            ? $"RDLC Bound: Reports/Travel.rdlc ({rdlcFields.Count} fields)"
            : $"Request #{Enc(header.RequestNo ?? travelId)}";

        string execDate = DateTime.Now.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

        return $@"
<!DOCTYPE html>
<html>
<head>
<meta charset='utf-8' />
<style>
  body {{ font-family: Calibri, Arial, sans-serif; padding: 14px; color: #111827; font-size: 11px; }}
  .org-hdr {{ display: flex; align-items: center; justify-content: center; gap: 8px; margin-bottom: 4px; }}
  .org-title {{ font-size: 16px; font-weight: bold; color: #A52A2A; }}
  .title {{ text-align: center; font-size: 15px; font-weight: bold; color: #111827; margin-bottom: 4px; }}
  .submeta {{ text-align: center; font-size: 10px; color: #6B7280; margin-bottom: 10px; }}
  table {{ width: 100%; border-collapse: collapse; }}
  th, td {{ border: 1px solid #D1D5DB; padding: 4px 6px; }}
  .lbl-brown {{ background: #A52A2A; color: #FFFFFF; font-weight: bold; font-size: 10px; text-align: center; width: 14%; }}
  .hdr-brown {{ background: #A52A2A; color: #FFFFFF; font-weight: bold; font-size: 10px; text-align: center; }}
  .sec-brown {{ background: #A52A2A; color: #FFFFFF; font-weight: bold; font-size: 10px; padding: 5px 8px; margin-top: 10px; }}
  .val-brown {{ color: #A52A2A; font-weight: bold; font-size: 10px; }}
  .tot-brown {{ color: #A52A2A; font-weight: bold; font-size: 10px; background: #FDF2F2; }}
  .center {{ text-align: center; }}
  .muted {{ color: #6B7280; }}
  .mt-8 {{ margin-top: 8px; }}
  .cert-box {{ border: 1px solid #D1D5DB; padding: 6px 8px; color: #A52A2A; font-weight: bold; font-size: 10px; }}
  .sum-table {{ width: 45%; margin-left: auto; margin-top: 8px; }}
  .footer-date {{ margin-top: 12px; text-align: right; color: #A52A2A; font-weight: bold; font-size: 10px; }}
</style>
</head>
<body>
  <div class='org-hdr'>
    {logoHtml}
    <span class='org-title'>Orient Energy Systems (Pvt.) Ltd.</span>
  </div>
  <div class='title'>Employee Travel Authorization Form</div>
  <div class='submeta'>{WebUtility.HtmlEncode(schemaInfo)} &bull; Type: {Enc(header.Type)} ({Enc(header.ApplicationType)})</div>

  <table>
    <tr>
      <td class='lbl-brown'>Employee Name</td>
      <td class='val-brown'>{Enc(header.EmpName)}</td>
      <td class='lbl-brown'>Emp Id</td>
      <td class='val-brown'>{Enc(header.EmpId)}</td>
      <td class='lbl-brown'>Request No</td>
      <td class='val-brown'>{Enc(header.RequestNo ?? travelId)}</td>
    </tr>
    <tr>
      <td class='lbl-brown'>Designation</td>
      <td class='val-brown'>{Enc(header.Designation)}</td>
      <td class='lbl-brown'>Region</td>
      <td class='val-brown'>{Enc(header.Region)}</td>
      <td class='lbl-brown'>No Of Days</td>
      <td class='val-brown'>{maxDays}</td>
    </tr>
    <tr>
      <td class='lbl-brown'>Department</td>
      <td class='val-brown'>{Enc(header.DepartmentName)}</td>
      <td class='lbl-brown'>Grade</td>
      <td class='val-brown'>{Enc(header.Grade)}</td>
      <td class='lbl-brown'>Charge To Dept</td>
      <td class='val-brown'>{Enc(header.ProjDept)}</td>
    </tr>
    <tr>
      <td class='lbl-brown'>Business Purpose</td>
      <td class='val-brown'>{Enc(header.BusinessPurpose)}</td>
      <td class='lbl-brown'>Application Type</td>
      <td class='val-brown'>{Enc(header.ApplicationType)}</td>
      <td class='lbl-brown'>Travel Type</td>
      <td class='val-brown'>{Enc(header.Type)}</td>
    </tr>
  </table>

  <div class='sec-brown'>TRAVEL ITINERARY AND JUSTIFICATION (Statement of purpose must include anticipated benefit to Orient):</div>
  <div class='cert-box'>{Enc(header.TravelJustification)}</div>

  {customerSectionHtml}

  <table class='mt-8'>
    <thead>
      <tr>
        <th class='hdr-brown'>Sequence</th>
        <th class='hdr-brown'>From Destination</th>
        <th class='hdr-brown'>To Destination</th>
        <th class='hdr-brown'>Departure Date</th>
        <th class='hdr-brown'>Departure Time</th>
        <th class='hdr-brown'>Return Date</th>
        <th class='hdr-brown'>Return Time</th>
      </tr>
    </thead>
    <tbody>{destSb}</tbody>
  </table>

  <table class='mt-8'>
    <thead>
      <tr>
        <th class='hdr-brown'>Dept Budget</th>
        <th class='hdr-brown'>Budget Utilized</th>
        <th class='hdr-brown'>Dept. Expense</th>
        <th class='hdr-brown'>Remaining Budget</th>
      </tr>
    </thead>
    <tbody>
      <tr>
        <td class='val-brown center'>{FmtMoney(deptBudget)}</td>
        <td class='val-brown center'>{FmtMoney(budgetUtilized)}</td>
        <td class='val-brown center'>{FmtMoney(deptBudgetAvail)}</td>
        <td class='val-brown center'>{FmtMoney(remainingBudget)}</td>
      </tr>
    </tbody>
  </table>

  <table class='mt-8'>
    <thead>
      <tr>
        <th class='hdr-brown'>Expenses</th>
        <th class='hdr-brown'>Project</th>
        <th class='hdr-brown'>Department</th>
        <th class='hdr-brown'>Employee</th>
        <th class='hdr-brown'>Other</th>
        <th class='hdr-brown'>Estimated Cost(PKR)</th>
        <th class='hdr-brown'>Actual Cost (PKR)</th>
      </tr>
    </thead>
    <tbody>
      {expSb}
      <tr class='tot-brown'>
        <td colspan='5' class='center'>Total</td>
        <td class='center'>{FmtMoney(sumEstimated)}</td>
        <td class='center'>{FmtMoney(sumActual)}</td>
      </tr>
    </tbody>
  </table>

  <table class='sum-table'>
    <tr>
      <td class='val-brown center'>Advance</td>
      <td class='val-brown center'>{FmtMoney(advancePkr)}</td>
    </tr>
    <tr>
      <td class='val-brown center'>Actual Expense</td>
      <td class='val-brown center'>{FmtMoney(totalActual)}</td>
    </tr>
  </table>

  <div class='sec-brown'>Employee Certification:</div>
  <div class='cert-box'>I certify that requested travel is appropriate and necessary for conducting company business, and agree to comply with its travel and lodging policies.</div>

  <table class='mt-8'>
    <thead>
      <tr>
        <th class='hdr-brown' colspan='7'>Work Flow Approval Hierarchy</th>
      </tr>
      <tr>
        <th class='hdr-brown'>Reporting</th>
        <th class='hdr-brown'>Deligated Person</th>
        <th class='hdr-brown'>Email</th>
        <th class='hdr-brown'>Status</th>
        <th class='hdr-brown'>Remarks</th>
        <th class='hdr-brown'>Decision Approval Name</th>
        <th class='hdr-brown'>Reminder</th>
      </tr>
    </thead>
    <tbody>{wfSb}</tbody>
  </table>

  <div class='footer-date'>{WebUtility.HtmlEncode(execDate)}</div>
</body>
</html>";
    }
}