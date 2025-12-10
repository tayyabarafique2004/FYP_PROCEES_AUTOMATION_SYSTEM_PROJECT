using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore; // Required for Include()
using FYP_Group_Project.Data;        // Required for ApplicationDbContext
using FYP_Group_Project.Models;      // Required for ProjectGroup
using System.Linq;
using System.Threading.Tasks;

namespace FYP_Group_Project.Controllers
{
    [Authorize(Roles = "HOD")]
    public class HODController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HODController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: HOD/Dashboard
        public async Task<IActionResult> Dashboard()
        {
            // 1. Fetch all projects that are relevant to HOD
            // We include GroupMembers -> Student to show names in the view
            var hodProjects = await _context.ProjectGroups
                .Include(g => g.GroupMembers)
                .ThenInclude(gm => gm.Student)
                .Where(g => g.Status == "SubmittedToHOD" || g.Status == "SentToExamCentre")
                .ToListAsync();

            // 2. Filter Pending Approvals
            var pendingApprovals = hodProjects
                .Where(g => g.Status == "SubmittedToHOD")
                .ToList();

            // 3. Filter History
            var finalizedProjects = hodProjects
                .Where(g => g.Status == "SentToExamCentre")
                .ToList();

            ViewBag.Finalized = finalizedProjects;

            return View(pendingApprovals);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveAndSend(int projectId) // Changed string to int
        {
            var project = await _context.ProjectGroups.FindAsync(projectId);

            if (project != null)
            {
                // Update the main status to complete the lifecycle
                project.Status = "SentToExamCentre";
                
                // Also update all stage statuses to ensure consistency
                project.StatusSRS = "Completed";
                project.StatusDefense = "Completed";
                project.StatusThesis = "Completed";
                project.CurrentStage = "5_Completed";
                
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Result for '{project.ProjectTitle}' has been approved and sent to Exam Centre.";
            }
            else
            {
                TempData["ErrorMessage"] = "Project not found.";
            }

            return RedirectToAction(nameof(Dashboard));
        }
    }
}