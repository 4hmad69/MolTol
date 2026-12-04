
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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

        var shops = await _shopRepository.GetAllAsync(
            cancellationToken: cancellationToken);

        var model = new AdminDashboardViewModel
        {
            TotalProducts = products.Count,
            TotalCategories = categories.Count,
            ActiveCategories = categories.Count(c => c.IsActive),
            InactiveCategories = categories.Count(c => !c.IsActive),
            ActiveProducts = products.Count(p => p.IsActive),
            InactiveProducts = products.Count(p => !p.IsActive),
            ActiveAreas = areas.Count(a => a.IsActive),
            InactiveAreas = areas.Count(a => !a.IsActive),
            TotalAreas = areas.Count,
            TotalShops = shops.Count,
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
    public async Task<IActionResult> Shops(
        CancellationToken cancellationToken)
    {
        var shops = await _shopRepository.GetAllAsync(
            cancellationToken: cancellationToken);

        return View(shops);
    }

    [HttpGet]
    public async Task<IActionResult> CreateShop(
        CancellationToken cancellationToken)
    {
        await LoadAreasAsync(
            activeOnly: true,
            cancellationToken);

        return View(new Shop());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateShop(
        Shop shop,
        CancellationToken cancellationToken)
    {
        shop.Name = shop.Name?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(shop.Name))
        {
            ModelState.AddModelError(
                nameof(shop.Name),
                "Shop name is required.");
        }

        var areas = await _areaRepository.GetAllAsync(
            activeOnly: true,
            cancellationToken: cancellationToken);

        if (shop.AreaId <= 0 ||
            !areas.Any(a => a.AreaId == shop.AreaId))
        {
            ModelState.AddModelError(
                nameof(shop.AreaId),
                "Please select a valid active area.");
        }

        var existingShops = await _shopRepository.GetAllAsync(
            cancellationToken: cancellationToken);

        if (existingShops.Any(s =>
            s.AreaId == shop.AreaId &&
            s.Name.Equals(
                shop.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(shop.Name),
                "A shop with this name already exists in the selected area.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAreasAsync(
                activeOnly: true,
                cancellationToken);

            return View(shop);
        }

        shop.Status = "Approved";
        shop.SuggestedByUserId = null;

        await _shopRepository.AddAsync(
            shop,
            cancellationToken);

        TempData["Success"] = "Shop added successfully.";

        return RedirectToAction(nameof(Shops));
    }

    [HttpGet]
    public async Task<IActionResult> EditShop(
        int id,
        CancellationToken cancellationToken)
    {
        var shop = await _shopRepository.GetByIdAsync(
            id,
            cancellationToken);

        if (shop is null)
        {
            return NotFound();
        }

        await LoadAreasAsync(
            activeOnly: false,
            cancellationToken);

        return View(shop);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditShop(
        Shop shop,
        CancellationToken cancellationToken)
    {
        shop.Name = shop.Name?.Trim() ?? string.Empty;

        if (shop.ShopId <= 0)
        {
            return BadRequest();
        }

        var existingShop = await _shopRepository.GetByIdAsync(
            shop.ShopId,
            cancellationToken);

        if (existingShop is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(shop.Name))
        {
            ModelState.AddModelError(
                nameof(shop.Name),
                "Shop name is required.");
        }

        var areas = await _areaRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        var selectedArea = areas.FirstOrDefault(
            a => a.AreaId == shop.AreaId);

        if (selectedArea is null ||
            (!selectedArea.IsActive &&
             shop.AreaId != existingShop.AreaId))
        {
            ModelState.AddModelError(
                nameof(shop.AreaId),
                "Please select a valid active area.");
        }

        var allShops = await _shopRepository.GetAllAsync(
            cancellationToken: cancellationToken);

        if (allShops.Any(s =>
            s.ShopId != shop.ShopId &&
            s.AreaId == shop.AreaId &&
            s.Name.Equals(
                shop.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(shop.Name),
                "Another shop with this name already exists in the selected area.");
        }

        if (!ModelState.IsValid)
        {
            shop.Status = existingShop.Status;
            shop.CreatedAt = existingShop.CreatedAt;
            shop.SuggestedByUserId = existingShop.SuggestedByUserId;

            await LoadAreasAsync(
                activeOnly: false,
                cancellationToken);

            return View(shop);
        }

        shop.Status = existingShop.Status;
        shop.CreatedAt = existingShop.CreatedAt;
        shop.SuggestedByUserId = existingShop.SuggestedByUserId;

        await _shopRepository.UpdateAsync(
            shop,
            cancellationToken);

        TempData["Success"] = "Shop updated successfully.";

        return RedirectToAction(nameof(Shops));
    }

    private async Task LoadAreasAsync(
        bool activeOnly,
        CancellationToken cancellationToken)
    {
        var areas = await _areaRepository.GetAllAsync(
            activeOnly: activeOnly,
            cancellationToken: cancellationToken);

        ViewBag.Areas = new SelectList(
            areas,
            "AreaId",
            "Name");
    }

    [HttpGet]
    public async Task<IActionResult> Areas(
        CancellationToken cancellationToken)
    {
        var areas = await _areaRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        return View(areas);
    }

    [HttpGet]
    public IActionResult CreateArea()
    {
        return View(new Area { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateArea(
        Area area,
        CancellationToken cancellationToken)
    {
        area.Name = area.Name?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(area.Name))
        {
            ModelState.AddModelError(
                nameof(area.Name),
                "Area name is required.");
        }

        var existingAreas = await _areaRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (existingAreas.Any(a =>
            a.Name.Equals(
                area.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(area.Name),
                "An area with this name already exists.");
        }

        if (!ModelState.IsValid)
        {
            return View(area);
        }

        area.IsActive = true;

        await _areaRepository.AddAsync(
            area,
            cancellationToken);

        TempData["Success"] = "Area added successfully.";

        return RedirectToAction(nameof(Areas));
    }

    [HttpGet]
    public async Task<IActionResult> EditArea(
        int id,
        CancellationToken cancellationToken)
    {
        var area = await _areaRepository.GetByIdAsync(
            id,
            cancellationToken);

        if (area is null)
        {
            return NotFound();
        }

        return View(area);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditArea(
        Area area,
        CancellationToken cancellationToken)
    {
        area.Name = area.Name?.Trim() ?? string.Empty;

        if (area.AreaId <= 0)
        {
            return BadRequest();
        }

        var existingArea = await _areaRepository.GetByIdAsync(
            area.AreaId,
            cancellationToken);

        if (existingArea is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(area.Name))
        {
            ModelState.AddModelError(
                nameof(area.Name),
                "Area name is required.");
        }

        var allAreas = await _areaRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (allAreas.Any(a =>
            a.AreaId != area.AreaId &&
            a.Name.Equals(
                area.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(area.Name),
                "Another area already uses this name.");
        }

        if (!ModelState.IsValid)
        {
            area.IsActive = existingArea.IsActive;
            return View(area);
        }

        area.IsActive = existingArea.IsActive;

        await _areaRepository.UpdateAsync(
            area,
            cancellationToken);

        TempData["Success"] = "Area updated successfully.";

        return RedirectToAction(nameof(Areas));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAreaStatus(
        int areaId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (areaId <= 0)
        {
            return BadRequest();
        }

        var area = await _areaRepository.GetByIdAsync(
            areaId,
            cancellationToken);

        if (area is null)
        {
            return NotFound();
        }

        var updated = await _areaRepository.SetActiveAsync(
            areaId,
            isActive,
            cancellationToken);

        if (!updated)
        {
            TempData["Error"] = "Unable to update area status.";
        }
        else
        {
            TempData["Success"] = isActive
                ? "Area activated successfully."
                : "Area deactivated successfully.";
        }

        return RedirectToAction(nameof(Areas));
    }

    [HttpGet]
    public async Task<IActionResult> Products(
        CancellationToken cancellationToken)
    {
        var products = await _productRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        return View(products);
    }

    [HttpGet]
    public async Task<IActionResult> CreateProduct(
        CancellationToken cancellationToken)
    {
        await LoadCategoriesAsync(
            activeOnly: true,
            cancellationToken);

        return View(new Product { IsActive = true });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateProduct(
        Product product,
        CancellationToken cancellationToken)
    {
        product.Name = product.Name?.Trim() ?? string.Empty;
        product.Unit = product.Unit?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(product.Name))
        {
            ModelState.AddModelError(
                nameof(product.Name),
                "Product name is required.");
        }

        if (string.IsNullOrWhiteSpace(product.Unit))
        {
            ModelState.AddModelError(
                nameof(product.Unit),
                "Product unit is required.");
        }

        var categories = await _categoryRepository.GetAllAsync(
            activeOnly: true,
            cancellationToken: cancellationToken);

        if (product.CategoryId <= 0 ||
            !categories.Any(c => c.CategoryId == product.CategoryId))
        {
            ModelState.AddModelError(
                nameof(product.CategoryId),
                "Please select a valid active category.");
        }

        var existingProducts = await _productRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (existingProducts.Any(p =>
            p.CategoryId == product.CategoryId &&
            p.Name.Equals(
                product.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(product.Name),
                "This product already exists in the selected category.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCategoriesAsync(
                activeOnly: true,
                cancellationToken);

            return View(product);
        }

        product.IsActive = true;

        await _productRepository.AddAsync(
            product,
            cancellationToken);

        TempData["Success"] = "Product added successfully.";

        return RedirectToAction(nameof(Products));
    }

    [HttpGet]
    public async Task<IActionResult> EditProduct(
        int id,
        CancellationToken cancellationToken)
    {
        var product = await _productRepository.GetByIdAsync(
            id,
            cancellationToken);

        if (product is null)
        {
            return NotFound();
        }

        await LoadCategoriesAsync(
            activeOnly: false,
            cancellationToken);

        return View(product);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditProduct(
        Product product,
        CancellationToken cancellationToken)
    {
        product.Name = product.Name?.Trim() ?? string.Empty;
        product.Unit = product.Unit?.Trim() ?? string.Empty;

        if (product.ProductId <= 0)
        {
            return BadRequest();
        }

        var existingProduct = await _productRepository.GetByIdAsync(
            product.ProductId,
            cancellationToken);

        if (existingProduct is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(product.Name))
        {
            ModelState.AddModelError(
                nameof(product.Name),
                "Product name is required.");
        }

        if (string.IsNullOrWhiteSpace(product.Unit))
        {
            ModelState.AddModelError(
                nameof(product.Unit),
                "Product unit is required.");
        }

        var categories = await _categoryRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        var selectedCategory = categories.FirstOrDefault(
            c => c.CategoryId == product.CategoryId);

        if (selectedCategory is null ||
            (!selectedCategory.IsActive &&
             product.CategoryId != existingProduct.CategoryId))
        {
            ModelState.AddModelError(
                nameof(product.CategoryId),
                "Please select a valid active category.");
        }

        var allProducts = await _productRepository.GetAllAsync(
            activeOnly: false,
            cancellationToken: cancellationToken);

        if (allProducts.Any(p =>
            p.ProductId != product.ProductId &&
            p.CategoryId == product.CategoryId &&
            p.Name.Equals(
                product.Name,
                StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(
                nameof(product.Name),
                "Another product with this name already exists in the selected category.");
        }

        if (!ModelState.IsValid)
        {
            product.IsActive = existingProduct.IsActive;

            await LoadCategoriesAsync(
                activeOnly: false,
                cancellationToken);

            return View(product);
        }

        product.IsActive = existingProduct.IsActive;

        await _productRepository.UpdateAsync(
            product,
            cancellationToken);

        TempData["Success"] = "Product updated successfully.";

        return RedirectToAction(nameof(Products));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetProductStatus(
        int productId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (productId <= 0)
        {
            return BadRequest();
        }

        var product = await _productRepository.GetByIdAsync(
            productId,
            cancellationToken);

        if (product is null)
        {
            return NotFound();
        }

        var updated = await _productRepository.SetActiveAsync(
            productId,
            isActive,
            cancellationToken);

        if (!updated)
        {
            TempData["Error"] = "Unable to update product status.";
        }
        else
        {
            TempData["Success"] = isActive
                ? "Product activated successfully."
                : "Product deactivated successfully.";
        }

        return RedirectToAction(nameof(Products));
    }

    private async Task LoadCategoriesAsync(
        bool activeOnly,
        CancellationToken cancellationToken)
    {
        var categories = await _categoryRepository.GetAllAsync(
            activeOnly: activeOnly,
            cancellationToken: cancellationToken);

        ViewBag.Categories = new SelectList(
            categories,
            "CategoryId",
            "Name");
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
