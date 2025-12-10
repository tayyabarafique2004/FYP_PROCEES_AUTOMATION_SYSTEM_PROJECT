using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using FYP_Group_Project.Models;
using System.Threading.Tasks;

namespace FYP_Group_Project.Controllers
{
    [Authorize] // Locks the controller so only logged-in users can enter
    public class DashboardController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public DashboardController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        // GET: /Dashboard
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            // -----------------------------------------------------------
            // THE TRAFFIC COP: Redirect based on Role
            // -----------------------------------------------------------

            // 1. Student
            if (await _userManager.IsInRoleAsync(user, "Student"))
            {
                return RedirectToAction("Dashboard", "Student");
            }

            // 2. Supervisor
            else if (await _userManager.IsInRoleAsync(user, "Supervisor"))
            {
                return RedirectToAction("Dashboard", "Supervisor");
            }

            // 3. Coordinator
            else if (await _userManager.IsInRoleAsync(user, "Coordinator"))
            {
                return RedirectToAction("Dashboard", "Coordinator");
            }

            // 4. Internal Evaluator
            else if (await _userManager.IsInRoleAsync(user, "Internal"))
            {
                return RedirectToAction("Dashboard", "InternalEvaluator");
            }

            // 5. External Examiner
            else if (await _userManager.IsInRoleAsync(user, "External"))
            {
                return RedirectToAction("Dashboard", "ExternalEvaluator");
            }

            // 6. HOD (Head of Department) - NEW ADDITION
            else if (await _userManager.IsInRoleAsync(user, "HOD"))
            {
                return RedirectToAction("Dashboard", "HOD");
            }

            // 7. Administrator
            else if (await _userManager.IsInRoleAsync(user, "Administrator"))
            {
                // Redirect Admin to Coordinator dashboard for now, or specific Admin dashboard if created
                return RedirectToAction("Dashboard", "Coordinator"); 
            }

            // 8. Fallback (Safe default to prevent crashing)
            return Content("Access Denied: You do not have a valid role assigned for a dashboard.");
        }
    }
}