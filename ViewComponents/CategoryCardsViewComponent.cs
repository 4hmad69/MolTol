using Microsoft.AspNetCore.Mvc;
using MolTol.Interfaces;

namespace MolTol.ViewComponents;

public class CategoryCardsViewComponent : ViewComponent
{
    private readonly ICategoryRepository _categoryRepository;

    public CategoryCardsViewComponent(ICategoryRepository categoryRepository)
    {
        _categoryRepository = categoryRepository;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var categories = await _categoryRepository.GetAllAsync(activeOnly: true);

        return View(categories);
    }
}