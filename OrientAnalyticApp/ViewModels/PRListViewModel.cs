using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.ViewModels;

public partial class PRListViewModel : ObservableObject
{
    public ObservableCollection<PurchaseRequisition> Requisitions { get; } = new();

    [ObservableProperty]
    private PurchaseRequisition? _selectedRequisition;

    [ObservableProperty]
    private bool _isDetailsModalVisible;

    [ObservableProperty]
    private int _totalCount;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isDocumentPreviewVisible;

    public PRListViewModel()
    {
        // Keep empty so PRListPage opens immediately
    }

    public async Task InitializeAsync()
    {
        IsLoading = true;
        await Task.Delay(300); // Replace with real API call later

        if (Requisitions.Count == 0)
            LoadSampleRequisitions();

        IsLoading = false;
    }

    private void LoadSampleRequisitions()
    {
        Requisitions.Clear();

        Requisitions.Add(new PurchaseRequisition
        {
            PrNumber = "PR-2026-0142",
            Title = "Caterpillar 3516B Generator Spare Parts",
            RequestedBy = "Bilal Ahmed",
            Department = "Power Generation",
            Date = "20 Nov 2026",
            EstimatedAmount = "PKR 245,000",
            Supplier = "Allied Engineering & Services",
            Priority = "High",
            CostCenter = "CC-KHI-04",
            ItemsSummary = "• Oil Filter Element (x6)\n• Fuel Water Separator (x4)\n• Air Cleaner Cartridge (x2)",
            Remarks = "Urgent replacement required for client site scheduled maintenance.",
            PdfUrl = "https://portal.orient-power.com/docs/PR-2026-0142.pdf",
            Status = "Pending"
        });

        Requisitions.Add(new PurchaseRequisition
        {
            PrNumber = "PR-2026-0145",
            Title = "Data Center Server Rack & Online UPS Batteries",
            RequestedBy = "Usman Tariq",
            Department = "Information Technology",
            Date = "21 Nov 2026",
            EstimatedAmount = "PKR 510,000",
            Supplier = "MegaTech Solutions Pvt. Ltd.",
            Priority = "Normal",
            CostCenter = "CC-HO-01",
            ItemsSummary = "• 42U Network Server Cabinet (x1)\n• 12V 100Ah Deep Cycle Gel Battery (x8)",
            Remarks = "Backup power upgrade for ERP server room at Head Office.",
            PdfUrl = "https://portal.orient-power.com/docs/PR-2026-0145.pdf",
            Status = "Pending"
        });

        Requisitions.Add(new PurchaseRequisition
        {
            PrNumber = "PR-2026-0149",
            Title = "HSE Safety Helmets, Arc-Flash Gloves & Boots",
            RequestedBy = "Kamran Raza",
            Department = "Health, Safety & Environment",
            Date = "21 Nov 2026",
            EstimatedAmount = "PKR 68,500",
            Supplier = "SafeGuard Industrial Supplies",
            Priority = "Normal",
            CostCenter = "CC-KHI-02",
            ItemsSummary = "• Insulated Safety Helmets (x15)\n• High-Voltage Rubber Gloves (x10)\n• Steel-Toe Safety Boots (x12)",
            Remarks = "Quarterly PPE replenishment for field commissioning engineers.",
            PdfUrl = "https://portal.orient-power.com/docs/PR-2026-0149.pdf",
            Status = "Pending"
        });

        Requisitions.Add(new PurchaseRequisition
        {
            PrNumber = "PR-2026-0153",
            Title = "Digital Clamp Meters & Insulation Testers",
            RequestedBy = "Tariq Mehmood",
            Department = "O&M Field Operations",
            Date = "21 Nov 2026",
            EstimatedAmount = "PKR 132,000",
            Supplier = "Fluke Instruments Pakistan",
            Priority = "High",
            CostCenter = "CC-LHR-03",
            ItemsSummary = "• Fluke 376 FC True-RMS Clamp Meter (x2)\n• Fluke 1507 Insulation Resistance Tester (x1)",
            Remarks = "Required for Lahore regional service team diagnostics.",
            PdfUrl = "https://portal.orient-power.com/docs/PR-2026-0153.pdf",
            Status = "Pending"
        });

        TotalCount = Requisitions.Count;
    }

    [RelayCommand]
    private void OpenDetails(PurchaseRequisition? item)
    {
        if (item is null)
            return;

        SelectedRequisition = item;
        IsDetailsModalVisible = true;
    }

    [RelayCommand]
    private void CloseModal()
    {
        IsDetailsModalVisible = false;
        IsDocumentPreviewVisible = false;
    }

    [RelayCommand]
    private async Task ApproveAsync()
    {
        if (SelectedRequisition is null)
            return;

        SelectedRequisition.Status = "Approved";
        IsDetailsModalVisible = false;

        await Shell.Current.DisplayAlert(
            "PR Approved",
            $"{SelectedRequisition.PrNumber} has been marked as Approved.",
            "OK");
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (SelectedRequisition is null)
            return;

        SelectedRequisition.Status = "Rejected";
        IsDetailsModalVisible = false;

        await Shell.Current.DisplayAlert(
            "PR Rejected",
            $"{SelectedRequisition.PrNumber} has been marked as Rejected.",
            "OK");
    }

    [RelayCommand]
    private void OpenPdf()
    {
        if (SelectedRequisition is null)
            return;

        IsDocumentPreviewVisible = true;
    }

    [RelayCommand]
    private void CloseDocumentPreview()
    {
        IsDocumentPreviewVisible = false;
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}