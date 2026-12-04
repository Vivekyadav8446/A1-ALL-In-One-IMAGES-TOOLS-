using AllInOne.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AllInOne.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly VisitorService _visitorService;
    public DashboardController(VisitorService visitorService) => _visitorService = visitorService;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.Stats = await _visitorService.GetStatsAsync();
        return View(await _visitorService.GetRecentVisitsAsync());
    }
}