using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using MolTol.Interfaces;
using MolTol.Models;
using MolTol.Models.ViewModels;

namespace MolTol.Controllers;

public class HomeController : Controller
{
    private const string SelectedAreaSessionKey = "SelectedAreaId";
    private const string SelectedCategorySessionKey = "SelectedCategoryId";
    private const string SearchTermSessionKey = "PriceSearchTerm";

    private readonly ILogger<HomeController> _logger;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IAreaRepository _areaRepository;
    private readonly IPriceReportRepository _priceReportRepository;

    public HomeController(
        ILogger<HomeController> logger,
        ICategoryRepository categoryRepository,
        IAreaRepository areaRepository,
        IPriceReportRepository priceReportRepository)
    {
        _logger = logger;
        _categoryRepository = categoryRepository;
        _areaRepository = areaRepository;
        _priceReportRepository = priceReportRepository;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new HomePageViewModel
        {
            Categories = await _categoryRepository.GetAllAsync(
                cancellationToken: cancellationToken),

            Areas = await _areaRepository.GetAllAsync(
                cancellationToken: cancellationToken)
        };

        ViewBag.SelectedAreaId = HttpContext.Session.GetInt32(SelectedAreaSessionKey);
        ViewBag.SelectedCategoryId = HttpContext.Session.GetInt32(SelectedCategorySessionKey);
        ViewBag.SearchTerm = HttpContext.Session.GetString(SearchTermSessionKey) ?? "";

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SavePriceFilters(
        int? areaId,
        int? categoryId,
        string? searchTerm)
    {
        if (areaId.HasValue && areaId.Value > 0)
        {
            HttpContext.Session.SetInt32(SelectedAreaSessionKey, areaId.Value);
        }
        else
        {
            HttpContext.Session.Remove(SelectedAreaSessionKey);
        }

        if (categoryId.HasValue && categoryId.Value > 0)
        {
            HttpContext.Session.SetInt32(SelectedCategorySessionKey, categoryId.Value);
        }
        else
        {
            HttpContext.Session.Remove(SelectedCategorySessionKey);
        }

        searchTerm = searchTerm?.Trim();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            HttpContext.Session.SetString(
                SearchTermSessionKey,
                searchTerm.Length > 100 ? searchTerm[..100] : searchTerm);
        }
        else
        {
            HttpContext.Session.Remove(SearchTermSessionKey);
        }

        return Ok();
    }

    [HttpGet]
    public async Task<IActionResult> GetPriceComparisons(
        int? categoryId,
        int? areaId,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        var results = await _priceReportRepository.GetApprovedComparisonsAsync(
            categoryId,
            areaId,
            searchTerm,
            cancellationToken);

        return Json(results);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}