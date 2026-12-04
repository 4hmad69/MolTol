using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MolTol.Hubs;
using MolTol.Interfaces;
using MolTol.Models;
using MolTol.Models.ViewModels;

namespace MolTol.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly IProductRepository _productRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IAreaRepository _areaRepository;
    private readonly IPriceReportRepository _priceReportRepository;
    private readonly IShopRepository _shopRepository;
    private readonly IHubContext<NotificationHub> _notificationHub;

    public AdminController(
        IProductRepository productRepository,
        ICategoryRepository categoryRepository,
        IAreaRepository areaRepository,
        IPriceReportRepository priceReportRepository,
        IShopRepository shopRepository,
        IHubContext<NotificationHub> notificationHub)
    {
        _productRepository = productRepository;
        _categoryRepository = categoryRepository;
        _areaRepository = areaRepository;
        _priceReportRepository = priceReportRepository;
        _shopRepository = shopRepository;
        _notificationHub = notificationHub;
    }

    
    [HttpGet]
    public async Task<IActionResult> Index(
    CancellationToken cancellationToken)
    {
        var products = await _productRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        var categories = await _categoryRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        var areas = await _areaRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        var model = new AdminDashboardViewModel
        {
            TotalProducts = products.Count,
            TotalCategories = categories.Count,
            ActiveCategories = categories.Count(c => c.IsActive),
            InactiveCategories = categories.Count(c => !c.IsActive),
            TotalAreas = areas.Count,
            TotalReports = await _priceReportRepository.CountAsync(
                cancellationToken: cancellationToken),
            PendingReports = await _priceReportRepository.CountAsync(
                "Pending",
                cancellationToken),
            PendingPriceReports = await _priceReportRepository.GetAllAsync(
                "Pending",
                cancellationToken),
            PendingShops = await _shopRepository.GetAllAsync(
                status: "Pending",
                cancellationToken: cancellationToken)
        };

        return View(model);
    }


    [HttpGet]
    public async Task<IActionResult> Categories(
        CancellationToken cancellationToken)
    {
        var categories = await _categoryRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        return View(categories);
    }

    [HttpGet]
    public IActionResult CreateCategory()
    {
        return View(new Category { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(
        Category category,
        CancellationToken cancellationToken)
    {
        category.Name = category.Name?.Trim() ?? string.Empty;
        category.Description = category.Description?.Trim();

        if (string.IsNullOrWhiteSpace(category.Name))
        {
            ModelState.AddModelError(
                nameof(category.Name),
                "Category name is required.");
        }

        var existingCategories = await _categoryRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (existingCategories.Any(c =>
            c.Name.Equals(
                category.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(category.Name),
                "A category with this name already exists.");
        }

        if (!ModelState.IsValid)
        {
            return View(category);
        }

        category.IsActive = true;

        await _categoryRepository.AddAsync(
            category,
            cancellationToken);

        TempData["Success"] = "Category added successfully.";

        return RedirectToAction(nameof(Categories));
    }

    [HttpGet]
    public async Task<IActionResult> EditCategory(
        int id,
        CancellationToken cancellationToken)
    {
        var category = await _categoryRepository.GetByIdAsync(
            id,
            cancellationToken);

        if (category is null)
        {
            return NotFound();
        }

        return View(category);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(
        Category category,
        CancellationToken cancellationToken)
    {
        category.Name = category.Name?.Trim() ?? string.Empty;
        category.Description = category.Description?.Trim();

        if (category.CategoryId <= 0)
        {
            return BadRequest();
        }

        var existingCategory = await _categoryRepository.GetByIdAsync(
            category.CategoryId,
            cancellationToken);

        if (existingCategory is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(category.Name))
        {
            ModelState.AddModelError(
                nameof(category.Name),
                "Category name is required.");
        }

        var allCategories = await _categoryRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (allCategories.Any(c =>
            c.CategoryId != category.CategoryId &&
            c.Name.Equals(
                category.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(category.Name),
                "Another category already uses this name.");
        }

        if (!ModelState.IsValid)
        {
            category.IsActive = existingCategory.IsActive;
            return View(category);
        }

        category.IsActive = existingCategory.IsActive;

        await _categoryRepository.UpdateAsync(
            category,
            cancellationToken);

        TempData["Success"] = "Category updated successfully.";

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCategoryStatus(
        int categoryId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (categoryId <= 0)
        {
            return BadRequest();
        }

        var category = await _categoryRepository.GetByIdAsync(
            categoryId,
            cancellationToken);

        if (category is null)
        {
            return NotFound();
        }

        var updated = await _categoryRepository.SetActiveAsync(
            categoryId,
            isActive,
            cancellationToken);

        if (!updated)
        {
            TempData["Error"] = "Unable to update category status.";
        }
        else
        {
            TempData["Success"] = isActive
                ? "Category activated successfully."
                : "Category deactivated successfully.";
        }

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePriceReportStatus(
        int reportId,
        string status,
        CancellationToken cancellationToken)
    {
        if (reportId <= 0 || status is not ("Approved" or "Rejected"))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid report information."
            });
        }

        var report = await _priceReportRepository.GetByIdAsync(
            reportId,
            cancellationToken);

        if (report is null)
        {
            return NotFound(new
            {
                success = false,
                message = "Report not found."
            });
        }

        var updated = await _priceReportRepository.UpdateStatusAsync(
            reportId,
            status,
            cancellationToken);

        if (!updated)
        {
            return NotFound(new
            {
                success = false,
                message = "Report not found or already reviewed."
            });
        }

        if (!string.IsNullOrWhiteSpace(report.UserId))
        {
            await _notificationHub.Clients
                .Group($"user_{report.UserId}")
                .SendAsync(
                    "ReceiveNotification",
                    $"Your price report has been {status.ToLower()}.",
                    cancellationToken);
        }

        return Json(new
        {
            success = true,
            message = $"Price report {status.ToLower()} successfully."
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateShopStatus(
        int shopId,
        string status,
        CancellationToken cancellationToken)
    {
        if (shopId <= 0 || status is not ("Approved" or "Rejected"))
        {
            return BadRequest(new
            {
                success = false,
                message = "Invalid shop information."
            });
        }

        var shop = await _shopRepository.GetByIdAsync(
            shopId,
            cancellationToken);

        if (shop is null)
        {
            return NotFound(new
            {
                success = false,
                message = "Shop not found."
            });
        }

        var updated = await _shopRepository.UpdateStatusAsync(
            shopId,
            status,
            cancellationToken);

        if (!updated)
        {
            return NotFound(new
            {
                success = false,
                message = "Shop not found or already reviewed."
            });
        }

        if (!string.IsNullOrWhiteSpace(shop.SuggestedByUserId))
        {
            await _notificationHub.Clients
                .Group($"user_{shop.SuggestedByUserId}")
                .SendAsync(
                    "ReceiveNotification",
                    $"Your shop suggestion has been {status.ToLower()}.",
                    cancellationToken);
        }

        return Json(new
        {
            success = true,
            message = $"Shop {status.ToLower()} successfully."
        });
    }
}
