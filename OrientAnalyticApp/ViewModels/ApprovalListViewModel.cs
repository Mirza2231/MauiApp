using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.ViewModels;

[QueryProperty(nameof(Doctype), "doctype")]
public partial class ApprovalListViewModel : ObservableObject
{
    private readonly ApiServices _apiServices;
    private readonly ISessionService _sessionService;

    private List<ApprovalWorkFlowItem> _allDoctypeItems = new();

    [ObservableProperty]
    private string _doctype = string.Empty;

    [ObservableProperty]
    private string _pageTitle = "Approvals";

    [ObservableProperty]
    private string _queueSubtitle = "Approval Queue";

    [ObservableProperty]
    private string _listHeaderLabel = "APPROVAL LIST";

    [ObservableProperty]
    private string _documentHeaderTitle = "APPROVAL DOCUMENT";

    [ObservableProperty]
    private string _countBadgeText = "0 Items";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _emptyMessage = "No data found";

    [ObservableProperty]
    private ApprovalWorkFlowItem? _selectedItem;

    [ObservableProperty]
    private bool _isDetailsModalVisible;

    [ObservableProperty]
    private bool _isDocumentPreviewVisible;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isOpeningDetails;

    public ObservableCollection<ApprovalWorkFlowItem> FilteredItems { get; } = new();

    public ApprovalListViewModel(ApiServices apiServices, ISessionService sessionService)
    {
        _apiServices = apiServices;
        _sessionService = sessionService;
    }

    partial void OnDoctypeChanged(string value)
    {
        string code = value?.Trim().ToUpperInvariant() ?? string.Empty;

        PageTitle = code switch
        {
            "PR" => "Purchase Requisitions",
            "PO" => "Purchase Orders",
            "ROP" => "Request for Payment",
            "TRAVEL" => "Travel Requests",
            "GATEPASS" or "GATE PASS" => "Gate Pass Requests",
            "LEAVEREQUEST" or "LEAVE REQUEST" or "LEAVE" => "Leave Requests",
            "PAYMENT" => "Payment Requests",
            _ => string.IsNullOrWhiteSpace(value) ? "Approvals" : $"{value} Approvals"
        };

        QueueSubtitle = $"{(string.IsNullOrWhiteSpace(value) ? "Approval" : value)} Approval Queue";
        ListHeaderLabel = $"{(string.IsNullOrWhiteSpace(value) ? "APPROVAL" : value.ToUpperInvariant())} LIST";
        DocumentHeaderTitle = $"{(string.IsNullOrWhiteSpace(value) ? "APPROVAL" : value.ToUpperInvariant())} DOCUMENT";
        EmptyMessage = "No data found";

        _ = LoadDataAsync(forceRefresh: false);
    }

    partial void OnSearchTextChanged(string value)
    {
        ApplySearchFilter();
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task OpenDetailsAsync(ApprovalWorkFlowItem? item)
    {
        if (item is null || IsOpeningDetails)
            return;

        try
        {
            IsOpeningDetails = true;
            await Task.Yield(); // UI thread par foran loader show karega

            SelectedItem = item;
            IsDocumentPreviewVisible = false;
            IsDetailsModalVisible = true;

            await Task.Delay(50); // Modal render complete hone tak loader hold rakhega
        }
        finally
        {
            IsOpeningDetails = false;
        }
    }

    [RelayCommand]
    private void CloseModal()
    {
        IsDetailsModalVisible = false;
    }

    [RelayCommand]
    private void OpenPdf()
    {
        if (SelectedItem is null)
            return;

        IsDocumentPreviewVisible = true;
    }

    [RelayCommand]
    private void CloseDocumentPreview()
    {
        IsDocumentPreviewVisible = false;
    }

    [RelayCommand]
    private async Task ApproveAsync()
    {
        if (SelectedItem == null) return;
        IsDetailsModalVisible = false;
        await Shell.Current.DisplayAlert("Approved", $"{SelectedItem.DocNo} marked for approval.", "OK");
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (SelectedItem == null) return;
        IsDetailsModalVisible = false;
        await Shell.Current.DisplayAlert("Rejected", $"{SelectedItem.DocNo} marked as rejected.", "OK");
    }

    public async Task LoadDataAsync(bool forceRefresh = false)
    {
        if (IsLoading && !forceRefresh)
            return;

        try
        {
            IsLoading = true;

            string empId = _sessionService.UserId ?? string.Empty;
            var allRecords = await _apiServices.GetApprovalWorkFlowDataAsync(empId, forceRefresh);

            _allDoctypeItems = allRecords
                .Where(x => !string.IsNullOrWhiteSpace(x.Doctype) &&
                            x.Doctype.Trim().Equals(Doctype?.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

            ApplySearchFilter();
        }
        catch (Exception ex)
        {
            _allDoctypeItems.Clear();
            FilteredItems.Clear();
            IsEmpty = true;
            EmptyMessage = "No data found";
            UpdateBadgeCount();

            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplySearchFilter()
    {
        FilteredItems.Clear();

        IEnumerable<ApprovalWorkFlowItem> query = _allDoctypeItems;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string term = SearchText.Trim();
            query = query.Where(x =>
                (!string.IsNullOrWhiteSpace(x.DocNo) && x.DocNo.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.SubmitByName) && x.SubmitByName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.DeptName) && x.DeptName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.VendorName) && x.VendorName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(x.SubjectTxt) && x.SubjectTxt.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        foreach (var item in query)
        {
            FilteredItems.Add(item);
        }

        IsEmpty = FilteredItems.Count == 0;
        EmptyMessage = "No data found";
        UpdateBadgeCount();
    }

    private void UpdateBadgeCount()
    {
        string label = string.IsNullOrWhiteSpace(Doctype) ? "Items" : $"{Doctype}s";
        CountBadgeText = $"{FilteredItems.Count} {label}";
    }


    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await LoadDataAsync(forceRefresh: true);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

}