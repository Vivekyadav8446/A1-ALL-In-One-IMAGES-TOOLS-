using AllInOne.Services;
using AllInOne.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

public class HomeController : Controller
{
    private readonly VisitorService _visitorService;

    public HomeController(VisitorService visitorService)
    {
        _visitorService = visitorService;
    }

    public async Task<IActionResult> Index()
    {
        var stats = await _visitorService.GetStatsAsync();

        var model = new HomeViewModel
        {
            VisitorStats = stats
        };

        return View(model);
    }

    public IActionResult Error() => View();
}