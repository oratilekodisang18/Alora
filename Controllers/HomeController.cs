using Microsoft.AspNetCore.Mvc;
using Alora.Helpers;

namespace Alora.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            var (action, controller) = RoleRouting.HomeFor(User.IsInRole);
            return RedirectToAction(action, controller);
        }
        return View();
    }

    public IActionResult Error() => View();
}
