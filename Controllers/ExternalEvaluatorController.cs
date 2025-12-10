using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FYP_Group_Project.Data;
using FYP_Group_Project.Models;
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace FYP_Group_Project.Controllers
{
    [Authorize(Roles = "ExternalEvaluator")]
    public class ExternalEvaluatorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExternalEvaluatorController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            // 1. Fetch Approved projects explicitly assigned to this External Evaluator
            var myProjects = await _context.ProjectGroups
                .Include(g => g.GroupMembers).ThenInclude(m => m.Student)
                .Where(g => g.ExternalEvaluatorId == user.Id && g.Status == "Approved")
                .ToListAsync();

            // 2. Fetch marks for validation
            var projectIds = myProjects.Select(p => p.Id).ToList();
            var relatedMarks = await _context.Marks
                .Where(m => projectIds.Contains(m.ProjectId))
                .ToListAsync();

            ViewBag.Marks = relatedMarks;
            ViewData["Title"] = "External Evaluation Dashboard";
            return View(myProjects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveExternalMarks(int projectId, decimal score)
        {
            // 1. Validation (Max 15)
            if (score < 0 || score > 15)
            {
                TempData["ErrorMessage"] = "Invalid score. External Marks are out of 15.";
                return RedirectToAction(nameof(Dashboard));
            }

            // 2. Prerequisite Check
            var projectMarks = await _context.Marks.Where(m => m.ProjectId == projectId).ToListAsync();
            bool hasInitial = projectMarks.Any(m => m.EvaluationType == "Initial");
            bool hasMidterm = projectMarks.Any(m => m.EvaluationType == "Midterm");

            if (!hasInitial || !hasMidterm)
            {
                TempData["ErrorMessage"] = "Cannot enter marks yet. Initial or Midterm defense is pending.";
                return RedirectToAction(nameof(Dashboard));
            }

            // 3. Save to Marks Table
            var existingMark = projectMarks.FirstOrDefault(m => m.EvaluationType == "Final_External");

            if (existingMark != null)
            {
                if (existingMark.IsLocked)
                {
                    TempData["ErrorMessage"] = "Marks are locked.";
                    return RedirectToAction(nameof(Dashboard));
                }
                existingMark.Score = score;
                existingMark.DateGraded = DateTime.Now;
            }
            else
            {
                var user = await _userManager.GetUserAsync(User);
                var newMark = new Mark
                {
                    ProjectId = projectId,
                    EvaluatorId = user?.Id,
                    EvaluationType = "Final_External",
                    Score = score,
                    TotalMarks = 15,
                    IsLocked = true
                };
                _context.Marks.Add(newMark);
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"External evaluation ({score}/15) saved successfully.";
            
            return RedirectToAction(nameof(Dashboard));
        }
    }
}