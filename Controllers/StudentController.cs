using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FYP_Group_Project.Models;
using FYP_Group_Project.Data;
using FYP_Group_Project.Services; 
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace FYP_Group_Project.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentController : Controller
    {
        private const int MAX_GROUP_SIZE = 3; 
        private const int MAX_SUPERVISOR_LOAD = 4; // Limit per supervisor
        
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;
        private readonly S3Service _s3Service; 

        public StudentController(UserManager<ApplicationUser> userManager, ApplicationDbContext context, S3Service s3Service)
        {
            _userManager = userManager;
            _context = context;
            _s3Service = s3Service;
        }

        // =============================================================
        // 1. DASHBOARD
        // =============================================================
        public async Task<IActionResult> Dashboard()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString)) return RedirectToAction("Login", "Account");
            int userId = int.Parse(userIdString);

            var user = await _userManager.GetUserAsync(User);

            // Fetch Group Info
            var myMembership = await _context.GroupMembers
                .Include(gm => gm.ProjectGroup)
                .ThenInclude(pg => pg.GroupMembers)
                .ThenInclude(m => m.Student)
                .FirstOrDefaultAsync(gm => gm.StudentId == userId);

            if (myMembership != null)
            {
                ViewBag.Group = myMembership.ProjectGroup;
            }

            // Fetch Announcements
            var announcements = await _context.Announcements
                .OrderByDescending(a => a.CreatedDate)
                .Take(5)
                .ToListAsync();

            ViewBag.Announcements = announcements;
            
            return View(user);
        }

        // =============================================================
        // 2. SUPERVISOR / PROPOSAL PAGE (GET)
        // =============================================================
        public async Task<IActionResult> Supervisor()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString)) return RedirectToAction("Login", "Account");
            int userId = int.Parse(userIdString);

            // 1. Get Group
            var myMembership = await _context.GroupMembers
                .Include(gm => gm.ProjectGroup)
                .ThenInclude(pg => pg.GroupMembers)
                .ThenInclude(m => m.Student)
                .FirstOrDefaultAsync(gm => gm.StudentId == userId);

            ProjectGroup? group = myMembership?.ProjectGroup;

            // 2. Get Stage Settings (UPDATED: Fetch by Order to handle renaming)
            var allStages = await _context.StageSettings
                                          .OrderBy(s => s.Id)
                                          .ToListAsync();

            // Pass full list to View for dynamic rendering
            ViewBag.Stages = allStages;

            // Map by Index for backward compatibility in View logic
            ViewBag.ProposalStage = allStages.Count > 0 ? allStages[0] : null;
            ViewBag.SrsStage      = allStages.Count > 1 ? allStages[1] : null;
            ViewBag.DefenseStage  = allStages.Count > 2 ? allStages[2] : null;
            ViewBag.ThesisStage   = allStages.Count > 3 ? allStages[3] : null;
            
            ViewBag.Group = group;
            ViewBag.CurrentUserId = userId;
            
            // 3. Get Supervisors
            ViewBag.Supervisors = await _userManager.GetUsersInRoleAsync("Supervisor");
            
            return View();
        }

        // =============================================================
        // 3. GROUP MANAGEMENT ACTIONS
        // =============================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateGroup()
        {
            var userId = int.Parse(_userManager.GetUserId(User));

            if (await _context.GroupMembers.AnyAsync(m => m.StudentId == userId)) 
            {
                TempData["ErrorMessage"] = "You are already in a group.";
                return RedirectToAction("Supervisor");
            }

            string code = Guid.NewGuid().ToString().Substring(0, 6).ToUpper();

            var project = new ProjectGroup
            {
                GroupCode = code,
                Status = "Incomplete",
                IsLocked = false,
                CurrentStage = "1_Proposal",
                CreatedById = userId
            };

            _context.ProjectGroups.Add(project);
            await _context.SaveChangesAsync(); 

            var member = new GroupMember
            {
                ProjectId = project.Id,
                StudentId = userId,
                IsLeader = true
            };

            _context.GroupMembers.Add(member);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Group Created! Code: {code}";
            return RedirectToAction("Supervisor");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> JoinGroup(string groupCode)
        {
            var userId = int.Parse(_userManager.GetUserId(User));

            if (await _context.GroupMembers.AnyAsync(m => m.StudentId == userId))
            {
                TempData["ErrorMessage"] = "You are already in a group.";
                return RedirectToAction("Supervisor");
            }

            var group = await _context.ProjectGroups
                .Include(g => g.GroupMembers)
                .FirstOrDefaultAsync(g => g.GroupCode == groupCode);

            if (group == null)
            {
                TempData["ErrorMessage"] = "Invalid Group Code.";
                return RedirectToAction("Supervisor");
            }

            if (group.IsLocked)
            {
                TempData["ErrorMessage"] = "This group is locked and cannot accept new members.";
                return RedirectToAction("Supervisor");
            }

            if (group.GroupMembers.Count >= MAX_GROUP_SIZE)
            {
                TempData["ErrorMessage"] = $"Group is full (Max {MAX_GROUP_SIZE}).";
                return RedirectToAction("Supervisor");
            }

            var newMember = new GroupMember
            {
                ProjectId = group.Id,
                StudentId = userId,
                IsLeader = false
            };

            _context.GroupMembers.Add(newMember);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Joined group successfully!";
            return RedirectToAction("Supervisor");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LeaveGroup(int groupId)
        {
            var userId = int.Parse(_userManager.GetUserId(User));
            
            var groupCheck = await _context.ProjectGroups.FindAsync(groupId);
            if (groupCheck != null && groupCheck.IsLocked)
            {
                TempData["ErrorMessage"] = "Group is locked. You cannot leave.";
                return RedirectToAction("Supervisor");
            }

            var membership = await _context.GroupMembers
                .FirstOrDefaultAsync(m => m.ProjectId == groupId && m.StudentId == userId);

            if (membership != null)
            {
                _context.GroupMembers.Remove(membership);
                
                var remainingMembers = await _context.GroupMembers.CountAsync(m => m.ProjectId == groupId && m.StudentId != userId);
                
                if (remainingMembers == 0)
                {
                    var group = await _context.ProjectGroups.FindAsync(groupId);
                    if (group != null) _context.ProjectGroups.Remove(group);
                }
                else if (membership.IsLeader)
                {
                    var nextLeader = await _context.GroupMembers.FirstOrDefaultAsync(m => m.ProjectId == groupId && m.StudentId != userId);
                    if (nextLeader != null)
                    {
                        nextLeader.IsLeader = true;
                        _context.GroupMembers.Update(nextLeader);
                    }
                }

                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "You have left the group.";
            }
            return RedirectToAction("Supervisor");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LockGroup(int groupId)
        {
            var userId = int.Parse(_userManager.GetUserId(User));
            
            var membership = await _context.GroupMembers
                .FirstOrDefaultAsync(m => m.ProjectId == groupId && m.StudentId == userId);

            if (membership == null || !membership.IsLeader)
            {
                TempData["ErrorMessage"] = "Only the Group Leader can lock the group.";
                return RedirectToAction("Supervisor");
            }

            var group = await _context.ProjectGroups.FindAsync(groupId);
            if (group != null)
            {
                group.IsLocked = true;
                group.Status = "Formed"; 
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Group Locked! You can now apply for a supervisor.";
            }

            return RedirectToAction("Supervisor");
        }

        // =============================================================
        // 4. SUBMIT PROPOSAL (Phase 1)
        // =============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SelectSupervisor(SupervisorApplicationViewModel model)
        {
            var userId = int.Parse(_userManager.GetUserId(User));

            // 1. Stage Validations (Stage 1 / Index 0)
            var stage = await _context.StageSettings.OrderBy(s => s.Id).FirstOrDefaultAsync();

            if (stage == null || !stage.IsActive) {
                TempData["ErrorMessage"] = "Proposal submissions are closed.";
                return RedirectToAction("Supervisor");
            }
            if (stage.Deadline < DateTime.Now) {
                TempData["ErrorMessage"] = "Proposal deadline has passed.";
                return RedirectToAction("Supervisor");
            }

            // 2. Group Validations
            var myMembership = await _context.GroupMembers.Include(gm => gm.ProjectGroup).FirstOrDefaultAsync(gm => gm.StudentId == userId);
            if (myMembership == null) return RedirectToAction("Supervisor");
            var group = myMembership.ProjectGroup;

            if (!group.IsLocked) {
                TempData["ErrorMessage"] = "Lock your group first.";
                return RedirectToAction("Supervisor");
            }

            // 3. Supervisor Load Check
            int currentLoad = await _context.ProjectGroups
                .CountAsync(g => g.SupervisorId == model.SupervisorId && 
                                (g.Status == "Approved" || g.Status == "Pending Review"));

            if (currentLoad >= MAX_SUPERVISOR_LOAD)
            {
                TempData["ErrorMessage"] = $"This supervisor has reached the limit of {MAX_SUPERVISOR_LOAD} groups. Please select another.";
                return RedirectToAction("Supervisor");
            }

            // 4. File Upload
            if (model.ProposalDocument != null && model.ProposalDocument.Length > 0) {
                string? url = await _s3Service.UploadFileAsync(model.ProposalDocument);
                if (url != null) group.ProposalDocumentUrl = url;
            }

            // 5. Update Group
            group.SupervisorId = model.SupervisorId;
            group.ProjectTitle = model.Title;
            group.ProjectDomain = model.Domain;
            group.ProjectFramework = model.Framework;
            group.Status = "Pending Review"; // Proposal submitted

            _context.ProjectGroups.Update(group);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Proposal submitted successfully!";
            return RedirectToAction("Supervisor");
        }

        // =============================================================
        // 5. SUBMIT SRS (Phase 2)
        // =============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitSRS(IFormFile srsDocument)
        {
            var userId = int.Parse(_userManager.GetUserId(User));

            var myMembership = await _context.GroupMembers.Include(gm => gm.ProjectGroup).FirstOrDefaultAsync(gm => gm.StudentId == userId);
            if (myMembership == null) return RedirectToAction("Supervisor");
            var group = myMembership.ProjectGroup;

            if (group.CurrentStage != "2_SRS") {
                TempData["ErrorMessage"] = "You are not in the SRS phase yet.";
                return RedirectToAction("Supervisor");
            }

            // Stage 2 (Index 1)
            var stage = await _context.StageSettings.OrderBy(s => s.Id).Skip(1).FirstOrDefaultAsync();

            if (stage == null || !stage.IsActive) {
                TempData["ErrorMessage"] = "SRS submissions are currently closed.";
                return RedirectToAction("Supervisor");
            }
            if (stage.Deadline < DateTime.Now) {
                TempData["ErrorMessage"] = "SRS deadline has passed.";
                return RedirectToAction("Supervisor");
            }

            if (srsDocument != null && srsDocument.Length > 0)
            {
                string? url = await _s3Service.UploadFileAsync(srsDocument);
                if (url != null) 
                {
                    group.SrsDocumentUrl = url;
                    
                    // --- CREATE DELIVERABLE (Fixes Supervisor Review View) ---
                    var deliverable = new Deliverable
                    {
                        ProjectGroupId = group.Id,
                        Title = "SRS Document",
                        StageType = "SRS",
                        SubmissionDate = DateTime.Now,
                        FilePath = url,
                        Status = "Pending"
                    };
                    _context.Deliverables.Add(deliverable);
                    // ---------------------------------------------------------
                }
            }

            group.StatusSRS = "Pending Review";
            _context.ProjectGroups.Update(group);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "SRS submitted successfully!";
            return RedirectToAction("Supervisor");
        }

        // =============================================================
        // 6. SUBMIT DEFENSE / MID TERM (Phase 3)
        // =============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitDefense(IFormFile defenseDocument)
        {
            var userId = int.Parse(_userManager.GetUserId(User));
            var myMembership = await _context.GroupMembers.Include(gm => gm.ProjectGroup).FirstOrDefaultAsync(gm => gm.StudentId == userId);
            if (myMembership == null) return RedirectToAction("Supervisor");
            var group = myMembership.ProjectGroup;

            if (group.CurrentStage != "3_SDS") {
                TempData["ErrorMessage"] = "You are not in the Defense/MidTerm phase yet.";
                return RedirectToAction("Supervisor");
            }

            // Stage 3 (Index 2)
            var stage = await _context.StageSettings.OrderBy(s => s.Id).Skip(2).FirstOrDefaultAsync();

            if (stage == null || !stage.IsActive) {
                TempData["ErrorMessage"] = "Submissions for this stage are closed.";
                return RedirectToAction("Supervisor");
            }
            if (stage.Deadline < DateTime.Now) {
                TempData["ErrorMessage"] = "Deadline has passed.";
                return RedirectToAction("Supervisor");
            }

            if (defenseDocument != null && defenseDocument.Length > 0)
            {
                string? url = await _s3Service.UploadFileAsync(defenseDocument);
                if (url != null) 
                {
                    group.DefenseDocumentUrl = url;

                    // --- CREATE DELIVERABLE (Fixes Supervisor Review View) ---
                    var deliverable = new Deliverable
                    {
                        ProjectGroupId = group.Id,
                        Title = stage.StageName + " Presentation", // Uses dynamic name (e.g., "Mid Term Presentation")
                        StageType = "SDS", 
                        SubmissionDate = DateTime.Now,
                        FilePath = url,
                        Status = "Pending"
                    };
                    _context.Deliverables.Add(deliverable);
                    // ---------------------------------------------------------
                }
            }

            group.StatusDefense = "Pending Review";
            _context.ProjectGroups.Update(group);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Submitted successfully!";
            return RedirectToAction("Supervisor");
        }

        // =============================================================
        // 7. SUBMIT THESIS / FINAL (Phase 4)
        // =============================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitThesis(IFormFile thesisDocument)
        {
            var userId = int.Parse(_userManager.GetUserId(User));
            var myMembership = await _context.GroupMembers.Include(gm => gm.ProjectGroup).FirstOrDefaultAsync(gm => gm.StudentId == userId);
            if (myMembership == null) return RedirectToAction("Supervisor");
            var group = myMembership.ProjectGroup;

            if (group.CurrentStage != "4_Final_Dev") {
                TempData["ErrorMessage"] = "You are not in the Final Thesis phase yet.";
                return RedirectToAction("Supervisor");
            }

            // Stage 4 (Index 3)
            var stage = await _context.StageSettings.OrderBy(s => s.Id).Skip(3).FirstOrDefaultAsync();

            if (stage == null || !stage.IsActive) {
                TempData["ErrorMessage"] = "Thesis submissions are closed.";
                return RedirectToAction("Supervisor");
            }
            if (stage.Deadline < DateTime.Now) {
                TempData["ErrorMessage"] = "Thesis deadline has passed.";
                return RedirectToAction("Supervisor");
            }

            if (thesisDocument != null && thesisDocument.Length > 0)
            {
                string? url = await _s3Service.UploadFileAsync(thesisDocument);
                if (url != null) 
                {
                    group.ThesisDocumentUrl = url;

                    // --- CREATE DELIVERABLE (Fixes Supervisor Review View) ---
                    var deliverable = new Deliverable
                    {
                        ProjectGroupId = group.Id,
                        Title = "Final Thesis",
                        StageType = "Thesis",
                        SubmissionDate = DateTime.Now,
                        FilePath = url,
                        Status = "Pending"
                    };
                    _context.Deliverables.Add(deliverable);
                    // ---------------------------------------------------------
                }
            }

            group.StatusThesis = "Pending Review";
            _context.ProjectGroups.Update(group);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Final Thesis submitted successfully!";
            return RedirectToAction("Supervisor");
        }

        // =============================================================
        // 8. UPCOMING EVENTS
        // =============================================================
        public async Task<IActionResult> UpcomingEvents()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString)) return RedirectToAction("Login", "Account");
            int userId = int.Parse(userIdString);

            var membership = await _context.GroupMembers
                .FirstOrDefaultAsync(gm => gm.StudentId == userId);

            var events = new List<UpcomingEventViewModel>();

            if (membership != null)
            {
                int groupId = membership.ProjectId;

                // Fetch Defenses
                var defenses = await _context.DefenseSchedules
                    .Where(d => d.ProjectGroupId == groupId)
                    .Select(d => new UpcomingEventViewModel
                    {
                        Title = d.DefenseType + " Defense",
                        EventType = "Defense",
                        StartDate = d.StartTime,
                        EndDate = d.EndTime,
                        Location = d.Location,
                        Status = "Scheduled" 
                    })
                    .ToListAsync();

                // Fetch Meetings
                var meetings = await _context.Meetings
                    .Where(m => m.ProjectGroupId == groupId)
                    .Select(m => new UpcomingEventViewModel
                    {
                        Title = m.Title,
                        EventType = "Meeting",
                        StartDate = m.MeetingDate,
                        EndDate = null,
                        Location = m.Location ?? "Online",
                        Status = m.IsCompleted ? "Completed" : "Confirmed"
                    })
                    .ToListAsync();

                events.AddRange(defenses);
                events.AddRange(meetings);
            }

            return View(events.OrderBy(e => e.StartDate));
        }

        // =============================================================
        // 9. VIEW RESULT
        // =============================================================
        public async Task<IActionResult> Result()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString)) return RedirectToAction("Login", "Account");
            int userId = int.Parse(userIdString);

            var membership = await _context.GroupMembers
                .Include(gm => gm.ProjectGroup)
                .FirstOrDefaultAsync(gm => gm.StudentId == userId);

            if (membership == null || membership.ProjectGroup == null)
            {
                ViewBag.Message = "You are not part of a project group yet.";
                return View("ResultLocked"); 
            }

            var project = membership.ProjectGroup;

            // HOD Approval Check
            bool isApproved = project.Status == "SentToExamCentre" || project.Status == "Completed" || project.Status == "Graded" || project.Status == "Verified";

            if (!isApproved)
            {
                ViewBag.Message = "Your final results have not been released by the HOD yet.";
                return View("ResultLocked");
            }

            var marks = await _context.Marks
                .Where(m => m.ProjectId == project.Id)
                .ToListAsync();

            var resultModel = new ProjectResult
            {
                ProjectId = project.Id,
                ScoreProposal = project.MarksProposal ?? 0, 
                ScoreInitial = marks.Where(m => m.EvaluationType == "Initial").Sum(m => m.Score),
                ScoreMidterm = marks.Where(m => m.EvaluationType == "Midterm").Sum(m => m.Score),
                ScoreFinalDefense = marks.Where(m => m.EvaluationType == "Final_Internal" || m.EvaluationType == "Final_External").Sum(m => m.Score),
                ScoreSupervision = marks.Where(m => m.EvaluationType == "Final_Supervisor").Sum(m => m.Score),
                CalculationDate = DateTime.Now
            };

            resultModel.FinalWeightedScore = 
                  resultModel.ScoreProposal
                + resultModel.ScoreInitial
                + resultModel.ScoreMidterm
                + resultModel.ScoreFinalDefense
                + resultModel.ScoreSupervision;

            resultModel.FinalLetterGrade = CalculateGrade(resultModel.FinalWeightedScore);

            return View(resultModel);
        }

        private string CalculateGrade(decimal score)
        {
            if (score >= 85) return "A";
            if (score >= 80) return "A-";
            if (score >= 75) return "B+";
            if (score >= 70) return "B";
            if (score >= 65) return "B-";
            if (score >= 60) return "C+";
            if (score >= 55) return "C";
            if (score >= 50) return "D";
            return "F";
        }
    }
}