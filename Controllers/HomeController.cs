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

    [HttpGet]
    public IActionResult Privacy() => View();

    [HttpGet]
    public IActionResult Terms() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}