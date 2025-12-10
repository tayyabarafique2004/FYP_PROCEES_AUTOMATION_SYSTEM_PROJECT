using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FYP_Group_Project.Data;
using FYP_Group_Project.Models;
using FYP_Group_Project.Services; 
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace FYP_Group_Project.Controllers
{
    [Authorize(Roles = "Supervisor")]
    public class SupervisorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly S3Service _s3Service;

        public SupervisorController(
            ApplicationDbContext context, 
            UserManager<ApplicationUser> userManager,
            S3Service s3Service)
        {
            _context = context;
            _userManager = userManager;
            _s3Service = s3Service;
        }

        // =============================================================
        // 1. DASHBOARD
        // =============================================================
        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            ViewBag.ActiveGroups = await _context.ProjectGroups
                .CountAsync(g => g.SupervisorId == user.Id && g.Status == "Approved");
            
            ViewBag.PendingProposals = await _context.ProjectGroups
                .CountAsync(g => g.SupervisorId == user.Id && g.Status == "Pending Review");

            ViewBag.UpcomingMeetings = await _context.Meetings
                .CountAsync(m => m.SupervisorId == user.Id && m.MeetingDate >= DateTime.Now);

            return View(user); 
        }

        // =============================================================
        // 2. PROJECT PROPOSALS
        // =============================================================
        public async Task<IActionResult> ProjectProposals()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var proposals = await _context.ProjectGroups
                .Include(g => g.GroupMembers)
                    .ThenInclude(gm => gm.Student) 
                .Where(g => g.SupervisorId == user.Id && g.Status == "Pending Review")
                .ToListAsync();

            return View(proposals);
        }

        // =============================================================
        // 3. MANAGE GROUPS
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> ManageGroups()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var myGroups = await _context.ProjectGroups
                .Include(g => g.GroupMembers)
                    .ThenInclude(gm => gm.Student)
                .Where(g => g.SupervisorId == user.Id)
                .OrderByDescending(g => g.Status == "Pending Review") 
                .ThenByDescending(g => g.Id)
                .ToListAsync();

            return View(myGroups);
        }

        // =============================================================
        // 4. PROPOSAL ACTIONS
        // =============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveProposal(int groupId)
        {
            var group = await _context.ProjectGroups.FindAsync(groupId);
            if (group != null)
            {
                group.Status = "Approved";
                group.CurrentStage = "2_SRS"; 
                group.StatusSRS = "Pending"; 
                group.SupervisorRemarks = null;

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Group {group.GroupCode} has been Approved!";
            }
            return RedirectToAction(nameof(ManageGroups));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectProposal(int groupId)
        {
            var group = await _context.ProjectGroups.FindAsync(groupId);
            if (group != null)
            {
                group.Status = "Rejected";
                await _context.SaveChangesAsync();
                TempData["ErrorMessage"] = $"Group {group.GroupCode} has been Rejected.";
            }
            return RedirectToAction(nameof(ManageGroups));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestRevision(int groupId, string remarks)
        {
            if (string.IsNullOrWhiteSpace(remarks))
            {
                TempData["ErrorMessage"] = "Remarks are required.";
                return RedirectToAction(nameof(ManageGroups));
            }

            var group = await _context.ProjectGroups.FindAsync(groupId);
            if (group != null)
            {
                group.Status = "Revision Required";
                group.SupervisorRemarks = remarks;
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Revision requested for Group {group.GroupCode}.";
            }
            return RedirectToAction(nameof(ManageGroups));
        }

        // =============================================================
        // 5. SCHEDULE MEETINGS
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> ScheduleMeetings()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var activeGroups = await _context.ProjectGroups
                .Where(g => g.SupervisorId == user.Id && g.Status == "Approved")
                .ToListAsync();

            ViewBag.Groups = activeGroups;

            var meetings = await _context.Meetings
                .Include(m => m.ProjectGroup)
                .Where(m => m.SupervisorId == user.Id)
                .OrderBy(m => m.MeetingDate)
                .ToListAsync();

            return View(meetings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScheduleMeetings(int groupId, string title, DateTime meetingDate, string location)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            if (meetingDate < DateTime.Now)
            {
                TempData["ErrorMessage"] = "Cannot schedule a meeting in the past.";
                return RedirectToAction(nameof(ScheduleMeetings));
            }

            var meeting = new Meeting
            {
                ProjectGroupId = groupId,
                SupervisorId = user.Id,
                Title = title,
                MeetingDate = meetingDate,
                Location = location,
                IsCompleted = false
            };

            _context.Meetings.Add(meeting);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Meeting scheduled successfully.";
            return RedirectToAction(nameof(ScheduleMeetings));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteMeeting(int meetingId)
        {
            var meeting = await _context.Meetings.FindAsync(meetingId);
            if (meeting != null)
            {
                _context.Meetings.Remove(meeting);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Meeting cancelled.";
            }
            return RedirectToAction(nameof(ScheduleMeetings));
        }

        // =============================================================
        // 6. DELIVERABLES REVIEW (UPDATED: Dynamic Stages & Auto-Advance)
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> DeliverablesReview()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            // 1. Fetch Deliverables
            var deliverables = await _context.Deliverables
                .Include(d => d.ProjectGroup)
                .Where(d => d.ProjectGroup.SupervisorId == user.Id)
                .OrderByDescending(d => d.SubmissionDate)
                .ToListAsync();

            // 2. Fetch Stage Settings (For dynamic renaming in the View)
            var stages = await _context.StageSettings.OrderBy(s => s.Id).ToListAsync();
            ViewBag.Stages = stages;

            // 3. Generate Presigned URLs
            foreach (var deliverable in deliverables)
            {
                if (!string.IsNullOrEmpty(deliverable.FilePath))
                {
                    deliverable.FilePath = _s3Service.GetPresignedUrl(deliverable.FilePath);
                }
            }

            return View(deliverables);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateDeliverableStatus(int id, string status, string? feedback, bool isUrgent)
        {
            var deliverable = await _context.Deliverables.FindAsync(id);
            if (deliverable == null)
            {
                TempData["ErrorMessage"] = "Deliverable not found.";
                return RedirectToAction(nameof(DeliverablesReview));
            }

            // 1. Update the specific Deliverable record
            deliverable.Status = status;
            if (!string.IsNullOrEmpty(feedback))
            {
                deliverable.SupervisorComments = feedback;
            }

            // 2. Update ProjectGroup Status & Advance Stage if Approved
            var group = await _context.ProjectGroups.FindAsync(deliverable.ProjectGroupId);
            if (group != null)
            {
                if (deliverable.StageType == "SRS")
                {
                    group.StatusSRS = (status == "Approved") ? "Approved" : "Revision Required";
                    // Auto-advance to Phase 3 (Defense/SDS)
                    if (status == "Approved") group.CurrentStage = "3_SDS"; 
                }
                else if (deliverable.StageType == "SDS" || deliverable.StageType == "Defense") 
                {
                    group.StatusDefense = (status == "Approved") ? "Approved" : "Revision Required";
                    // Auto-advance to Phase 4 (Thesis/Final)
                    if (status == "Approved") group.CurrentStage = "4_Final_Dev"; 
                }
                else if (deliverable.StageType == "Thesis" || deliverable.StageType == "Final") 
                {
                    group.StatusThesis = (status == "Approved") ? "Approved" : "Revision Required";
                    // Mark as Completed
                    if (status == "Approved") group.CurrentStage = "5_Completed"; 
                }
            }

            await _context.SaveChangesAsync();
            
            string msg = status == "Approved" ? "Deliverable approved & Stage updated." : "Revision requested.";
            TempData["SuccessMessage"] = msg;
            
            return RedirectToAction(nameof(DeliverablesReview));
        }

        // --- ViewDocument Helper ---
        public IActionResult ViewDocument(int id)
        {
            var deliverable = _context.Deliverables.Find(id);
            if (deliverable == null || string.IsNullOrEmpty(deliverable.FilePath))
            {
                return NotFound();
            }

            string presignedUrl = _s3Service.GetPresignedUrl(deliverable.FilePath);
            return Redirect(presignedUrl);
        }

        // =============================================================
        // 7. MARKS ENTRY
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> EnterMarks()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login", "Account");

            var myProjects = await _context.ProjectGroups
                .Where(g => g.SupervisorId == user.Id && g.Status == "Approved")
                .ToListAsync();

            var projectIds = myProjects.Select(p => p.Id).ToList();
            var relatedMarks = await _context.Marks
                .Where(m => projectIds.Contains(m.ProjectId))
                .ToListAsync();

            ViewBag.Marks = relatedMarks;
            return View(myProjects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveSupervisorMarks(int projectId, decimal score)
        {
            if (score < 0 || score > 30)
            {
                TempData["ErrorMessage"] = "Invalid score. Max 30.";
                return RedirectToAction(nameof(EnterMarks));
            }

            var projectMarks = await _context.Marks.Where(m => m.ProjectId == projectId).ToListAsync();

            bool hasInitial = projectMarks.Any(m => m.EvaluationType == "Initial");
            bool hasMidterm = projectMarks.Any(m => m.EvaluationType == "Midterm");
            bool hasInternal = projectMarks.Any(m => m.EvaluationType == "Final_Internal");
            bool hasExternal = projectMarks.Any(m => m.EvaluationType == "Final_External");

            if (!hasInitial || !hasMidterm || !hasInternal || !hasExternal)
            {
                TempData["ErrorMessage"] = "Cannot enter marks yet. Other evaluations pending.";
                return RedirectToAction(nameof(EnterMarks));
            }

            var existingMark = projectMarks.FirstOrDefault(m => m.EvaluationType == "Final_Supervisor");
            
            if (existingMark != null)
            {
                if (existingMark.IsLocked)
                {
                    TempData["ErrorMessage"] = "Marks are locked.";
                    return RedirectToAction(nameof(EnterMarks));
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
                    EvaluationType = "Final_Supervisor",
                    Score = score,
                    TotalMarks = 30,
                    IsLocked = true
                };
                _context.Marks.Add(newMark);
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Marks saved successfully.";
            return RedirectToAction(nameof(EnterMarks));
        }
    }
}