using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using WebOrchestrator.Models;

namespace WebOrchestrator.Controllers;

[Authorize]
public class HomeController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var contents = await db.Contents
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var vm = new ContentListViewModel
        {
            Contents    = contents,
            UserName    = User.Identity?.Name ?? "Unknown",
            DisplayName = User.Identity?.Name?.Split('\\').LastOrDefault() ?? "Unknown"
        };

        return View(vm);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
}
