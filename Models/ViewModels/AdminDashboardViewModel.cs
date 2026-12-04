using MolTol.Models;

namespace MolTol.Models.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalProducts { get; set; }
    public int TotalCategories { get; set; }
    public int ActiveCategories { get; set; }
    public int InactiveCategories { get; set; }
    public int TotalAreas { get; set; }
    public int TotalShops { get; set; }
    public int TotalReports { get; set; }
    public int PendingReports { get; set; }
    public int ActiveProducts { get; set; }
    public int InactiveProducts { get; set; }
    public int ActiveAreas { get; set; }
    public int InactiveAreas { get; set; }

    public IReadOnlyList<PriceReport> PendingPriceReports { get; set; } = [];
    public IReadOnlyList<Shop> PendingShops { get; set; } = [];
}