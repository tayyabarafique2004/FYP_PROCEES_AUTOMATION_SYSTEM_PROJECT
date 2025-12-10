using Microsoft.AspNetCore.Mvc;
using FYP_Group_Project.Models;
using System.Diagnostics;

namespace FYP_Group_Project.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            // If logged in -> Go to Dashboard
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Index", "Dashboard");
            }
            // If not logged in -> Go to Login Page
            return RedirectToAction("Login", "Account");
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}