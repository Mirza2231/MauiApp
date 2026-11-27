using CommunityToolkit.Mvvm.ComponentModel;

namespace OrientAnalyticApp.Models;

public partial class PurchaseRequisition : ObservableObject
{
    public string PrNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string RequestedBy { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string EstimatedAmount { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public string Priority { get; set; } = "Normal";
    public string CostCenter { get; set; } = string.Empty;
    public string ItemsSummary { get; set; } = string.Empty;
    public string Remarks { get; set; } = string.Empty;
    public string PdfUrl { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusBgColor))]
    [NotifyPropertyChangedFor(nameof(StatusTextColor))]
    private string _status = "Pending";

    public Color StatusBgColor => Status switch
    {
        "Approved" => Color.FromArgb("#DCFCE7"),
        "Rejected" => Color.FromArgb("#FEE2E2"),
        _ => Color.FromArgb("#FEF3C7")
    };

    public Color StatusTextColor => Status switch
    {
        "Approved" => Color.FromArgb("#15803D"),
        "Rejected" => Color.FromArgb("#B91C1C"),
        _ => Color.FromArgb("#B45309")
    };
}