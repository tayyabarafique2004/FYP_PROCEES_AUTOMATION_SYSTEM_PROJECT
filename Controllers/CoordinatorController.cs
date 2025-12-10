using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http; 
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity; 
using FYP_Group_Project.Data;
using FYP_Group_Project.Models;
using FYP_Group_Project.Services;
using System;
using System.Collections.Generic; 
using System.IO;
using System.Threading.Tasks;
using System.Linq; 
using System.Text; 

namespace FYP_Group_Project.Controllers
{
    // =============================================================
    // VIEW MODELS
    // =============================================================

    public class DashboardSubmissionViewModel
    {
        public string ID { get; set; } = "";
        public string ProjectTitle { get; set; } = "";
        public string Student { get; set; } = "";
        public string Date { get; set; } = "";
        public string Status { get; set; } = "";
    }

    public class CoordinatorDashboardViewModel
    {
        public List<DashboardSubmissionViewModel> Submissions { get; set; } = new List<DashboardSubmissionViewModel>();
        public List<StageSetting> Templates { get; set; } = new List<StageSetting>();
    }

    public class EvaluatorAssignmentViewModel
    {
        public ApplicationUser User { get; set; } = new ApplicationUser();
        public int AssignedGroupCount { get; set; }
    }

    public class UserAdminViewModel
    {
        public List<EvaluatorAssignmentViewModel> Evaluators { get; set; } = new List<EvaluatorAssignmentViewModel>();
    }

    public class FinalGradeViewModel
    {
        public int ProjectId { get; set; }
        public string GroupCode { get; set; } = string.Empty;
        public string ProjectTitle { get; set; } = string.Empty;
        public string SupervisorName { get; set; } = string.Empty;
        
        // Status is needed to control the "Send to HOD" button visibility
        public string Status { get; set; } = string.Empty; 

        public decimal Initial { get; set; }
        public decimal Midterm { get; set; }
        public decimal Internal { get; set; }
        public decimal External { get; set; }
        public decimal Supervisor { get; set; }
        public decimal Coordinator { get; set; }

        public decimal TotalScore => Initial + Midterm + Internal + External + Supervisor + Coordinator;
        
        public string Grade
        {
            get
            {
                if (TotalScore >= 85) return "A";
                if (TotalScore >= 80) return "A-";
                if (TotalScore >= 75) return "B+";
                if (TotalScore >= 70) return "B";
                if (TotalScore >= 65) return "B-";
                if (TotalScore >= 60) return "C+";
                if (TotalScore >= 50) return "C";
                return "F";
            }
        }
    }

    // =============================================================
    // MAIN CONTROLLER
    // =============================================================
    [Authorize(Roles = "Coordinator")]
    public class CoordinatorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole<int>> _roleManager; 
        private readonly S3Service _s3Service;

        public CoordinatorController(
            ApplicationDbContext context, 
            UserManager<ApplicationUser> userManager, 
            RoleManager<IdentityRole<int>> roleManager,
            S3Service s3Service)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _s3Service = s3Service;
        }

        // =============================================================
        // 1. DASHBOARD (LINKED TO DB)
        // =============================================================
        public async Task<IActionResult> Dashboard()
        {
            // 1. Fetch Real Projects from DB (Recent 10)
            var projects = await _context.ProjectGroups
                .Include(g => g.GroupMembers)
                    .ThenInclude(m => m.Student) // Include Student User data
                .OrderByDescending(g => g.Id)    // Show newest first
                .Take(10)
                .ToListAsync();

            // 2. Map to ViewModel
            var submissions = projects.Select(p => new DashboardSubmissionViewModel
            {
                ID = p.GroupCode,
                ProjectTitle = p.ProjectTitle ?? "Untitled Project",
                // Join all member names, putting the Leader first if possible
                Student = string.Join(", ", p.GroupMembers
                            .OrderByDescending(m => m.IsLeader)
                            .Select(m => m.Student.FullName ?? m.Student.UserName)),
                Date = "Active", // Placeholder or use a CreatedDate if available
                Status = p.Status
            }).ToList();

            // 3. Fetch Stage Settings (Timeline)
            var templates = await _context.StageSettings.OrderBy(s => s.Deadline).ToListAsync();

            var viewModel = new CoordinatorDashboardViewModel 
            { 
                Submissions = submissions, 
                Templates = templates 
            };

            return View(viewModel);
        }

        // =============================================================
        // 2. MANAGE TEMPLATES & TIMELINE
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> ManageTemplates()
        {
            var stages = await _context.StageSettings.ToListAsync();
            if (!stages.Any()) { ViewBag.Message = "No stages found. Please run the SQL Seed script."; }
            return View(stages);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStage(int id, DateTime deadline, IFormFile? templateFile, bool isActive)
        {
            var stage = await _context.StageSettings.FindAsync(id);
            if (stage == null) { TempData["ErrorMessage"] = "Stage not found."; return RedirectToAction(nameof(ManageTemplates)); }

            stage.Deadline = deadline;
            stage.IsActive = isActive;

            if (templateFile != null && templateFile.Length > 0)
            {
                string? url = await _s3Service.UploadFileAsync(templateFile);
                if (url != null) { stage.TemplateUrl = url; } else { TempData["ErrorMessage"] = "File upload failed to S3."; }
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"{stage.StageName} settings updated successfully!";
            return RedirectToAction(nameof(ManageTemplates));
        }
        
        public IActionResult DownloadTemplate(int templateId)
        {
            var stage = _context.StageSettings.Find(templateId);
            if (stage != null && !string.IsNullOrEmpty(stage.TemplateUrl))
            {
                return Redirect(_s3Service.GetPresignedUrl(stage.TemplateUrl));
            }
            TempData["ErrorMessage"] = "Template file not found.";
            return RedirectToAction(nameof(ManageTemplates));
        }

        // =============================================================
        // 3. USER ADMIN
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> UserAdmin()
        {
            var evaluatorUsers = await _userManager.Users.Where(u => u.EvaluatorType != null).ToListAsync();

            var internalCounts = await _context.ProjectGroups
                .Where(p => p.InternalEvaluatorId.HasValue).GroupBy(p => p.InternalEvaluatorId)
                .Select(g => new { UserId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.UserId, x => x.Count);

            var externalCounts = await _context.ProjectGroups
                .Where(p => p.ExternalEvaluatorId.HasValue).GroupBy(p => p.ExternalEvaluatorId)
                .Select(g => new { UserId = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.UserId, x => x.Count);

            var viewModel = new UserAdminViewModel
            {
                Evaluators = evaluatorUsers.Select(user => new EvaluatorAssignmentViewModel
                {
                    User = user,
                    AssignedGroupCount = user.EvaluatorType == "Internal" && internalCounts.ContainsKey(user.Id) ? internalCounts[user.Id] 
                                         : user.EvaluatorType == "External" && externalCounts.ContainsKey(user.Id) ? externalCounts[user.Id] : 0
                }).ToList()
            };
            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateEvaluator(string fullName, string username, string password, string evaluatorType)
        {
            if (await _userManager.FindByNameAsync(username) != null)
            {
                TempData["ErrorMessage"] = $"Username '{username}' is already taken.";
                return RedirectToAction(nameof(UserAdmin));
            }

            string specificRoleName = evaluatorType + "Evaluator";
            var newUser = new ApplicationUser
            {
                UserName = username, Email = $"{username}@temp.evaluator", FullName = fullName, EvaluatorType = evaluatorType, IsActive = true, EmailConfirmed = true
            };

            var result = await _userManager.CreateAsync(newUser, password);

            if (result.Succeeded)
            {
                if (!await _roleManager.RoleExistsAsync(specificRoleName))
                {
                    await _roleManager.CreateAsync(new IdentityRole<int>(specificRoleName));
                }
                await _userManager.AddToRoleAsync(newUser, specificRoleName); 
                TempData["SuccessMessage"] = $"{evaluatorType} Evaluator '{username}' created successfully.";
            }
            else
            {
                TempData["ErrorMessage"] = "Error: " + string.Join(", ", result.Errors.Select(e => e.Description));
            }
            return RedirectToAction(nameof(UserAdmin));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleUserStatus(string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                user.IsActive = !user.IsActive;
                await _userManager.UpdateAsync(user);
                TempData["SuccessMessage"] = $"User {user.UserName} has been {(user.IsActive ? "Activated" : "Disabled")}.";
            }
            return RedirectToAction(nameof(UserAdmin));
        }

        // =============================================================
        // 4. GROUP ASSIGNMENT
        // =============================================================
        [HttpGet]
        public async Task<IActionResult> AssignGroups()
        {
            var projects = await _context.ProjectGroups.Include(p => p.Supervisor).Where(p => p.Status == "Approved").ToListAsync();
            
            var internalUsers = await _userManager.Users.Where(u => u.EvaluatorType == "Internal").ToListAsync();
            var externalUsers = await _userManager.Users.Where(u => u.EvaluatorType == "External").ToListAsync();

            ViewBag.InternalEvaluators = internalUsers;
            ViewBag.ExternalEvaluators = externalUsers;

            return View(projects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignEvaluator(int projectId, int internalId, int externalId)
        {
            var project = await _context.ProjectGroups.FindAsync(projectId);
            if (project == null) { TempData["ErrorMessage"] = "Project not found."; return RedirectToAction(nameof(AssignGroups)); }

            project.InternalEvaluatorId = internalId > 0 ? (int?)internalId : null;
            project.ExternalEvaluatorId = externalId > 0 ? (int?)externalId : null;

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Evaluators assigned to {project.GroupCode}.";
            return RedirectToAction(nameof(AssignGroups));
        }

        // =============================================================
        // 5. MARKS MANAGEMENT (EnterResult)
        // =============================================================

        [HttpGet]
        public async Task<IActionResult> EnterResult()
        {
            var projects = await _context.ProjectGroups.Include(p => p.Supervisor).Where(p => p.Status == "Approved").ToListAsync();
            var marks = await _context.Marks.ToListAsync();
            ViewBag.Marks = marks; 
            return View(projects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCoordinatorMarks(int projectId, string phase, decimal score)
        {
            decimal maxScore = phase switch { "Proposal" => 0, "Initial" => 15, "Midterm" => 15, "Final_Coordinator" => 10, _ => 0 };

            if (phase != "Proposal" && (score > maxScore || score < 0))
            {
                TempData["ErrorMessage"] = $"Invalid score. Max allowed for {phase} is {maxScore}.";
                return RedirectToAction(nameof(EnterResult));
            }

            if (phase == "Initial")
            {
                bool propDone = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Proposal");
                if (!propDone) { TempData["ErrorMessage"] = "Cannot grade Initial. Proposal Defense not marked completed."; return RedirectToAction(nameof(EnterResult)); }
            }
            else if (phase == "Midterm")
            {
                bool initialDone = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Initial");
                if (!initialDone) { TempData["ErrorMessage"] = "Cannot grade Midterm. Initial Defense marks missing."; return RedirectToAction(nameof(EnterResult)); }
            }
            else if (phase == "Final_Coordinator")
            {
                bool midtermDone = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Midterm");
                if (!midtermDone) { TempData["ErrorMessage"] = "Cannot grade Final. Midterm Defense marks missing."; return RedirectToAction(nameof(EnterResult)); }
            }

            var existingMark = await _context.Marks.FirstOrDefaultAsync(m => m.ProjectId == projectId && m.EvaluationType == phase);

            if (existingMark != null)
            {
                if (existingMark.IsLocked) { TempData["ErrorMessage"] = "Marks are locked."; return RedirectToAction(nameof(EnterResult)); }
                existingMark.Score = score;
                existingMark.DateGraded = DateTime.Now;
            }
            else
            {
                var user = await _userManager.GetUserAsync(User);
                var newMark = new Mark
                {
                    ProjectId = projectId, EvaluatorId = user?.Id, EvaluationType = phase, Score = score, TotalMarks = maxScore, IsLocked = true
                };
                _context.Marks.Add(newMark);
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"{phase} {(phase == "Proposal" ? "marked as completed" : "marks saved")} successfully.";
            return RedirectToAction(nameof(EnterResult));
        }

        // =============================================================
        // 6. DEFENSE SCHEDULING
        // =============================================================
        
        [HttpGet]
        public async Task<IActionResult> ScheduleDefense()
        {
            var slots = await _context.DefenseSchedules
                .Include(s => s.ProjectGroup)
                .OrderBy(s => s.StartTime)
                .ToListAsync();

            var completedDefenses = await _context.Marks
                .Select(m => m.ProjectId + "-" + m.EvaluationType)
                .ToListAsync();
            
            ViewBag.CompletedDefenses = new HashSet<string>(completedDefenses);

            return View(slots);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkSlotComplete(int slotId)
        {
            var slot = await _context.DefenseSchedules.FindAsync(slotId);
            if (slot == null || slot.ProjectGroupId == null) 
            {
                TempData["ErrorMessage"] = "Invalid slot or no group assigned.";
                return RedirectToAction(nameof(ScheduleDefense));
            }

            bool alreadyMarked = await _context.Marks.AnyAsync(m => m.ProjectId == slot.ProjectGroupId && m.EvaluationType == slot.DefenseType);
            if (alreadyMarked)
            {
                TempData["SuccessMessage"] = "This defense is already marked as completed.";
                return RedirectToAction(nameof(ScheduleDefense));
            }

            if (slot.DefenseType == "Proposal")
            {
                var user = await _userManager.GetUserAsync(User);
                _context.Marks.Add(new Mark 
                {
                    ProjectId = slot.ProjectGroupId.Value,
                    EvaluatorId = user?.Id,
                    EvaluationType = "Proposal",
                    Score = 0,
                    TotalMarks = 0,
                    IsLocked = true,
                    DateGraded = DateTime.Now
                });
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Proposal marked as completed.";
            }
            else
            {
                TempData["SuccessMessage"] = $"Please enter marks to complete the {slot.DefenseType} defense.";
                return RedirectToAction(nameof(EnterResult)); 
            }

            return RedirectToAction(nameof(ScheduleDefense));
        }

        [HttpGet]
        public async Task<IActionResult> GetAvailableTimeSlots(DateTime date, string location = "Seminar Hall A", int duration = 30)
        {
            if (date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday) 
                return Json(new { message = "Weekends not allowed" });

            TimeSpan startOfDay = new TimeSpan(9, 0, 0);
            TimeSpan endOfDay = new TimeSpan(17, 0, 0);
            
            var breaks = new List<(TimeSpan Start, TimeSpan End)>
            {
                (new TimeSpan(11, 0, 0), new TimeSpan(11, 20, 0)),
                (new TimeSpan(13, 0, 0), new TimeSpan(14, 0, 0)),
                (new TimeSpan(15, 40, 0), new TimeSpan(16, 0, 0))
            };

            var existingSlots = await _context.DefenseSchedules
                .Where(s => s.StartTime.Date == date.Date && s.Location == location)
                .Select(s => new { s.StartTime, s.EndTime })
                .ToListAsync();

            var validSlots = new List<string>();
            TimeSpan current = startOfDay;

            while (current.Add(TimeSpan.FromMinutes(duration)) <= endOfDay)
            {
                TimeSpan end = current.Add(TimeSpan.FromMinutes(duration));
                bool hitsBreak = breaks.Any(b => (current < b.End && end > b.Start));
                bool hitsExisting = existingSlots.Any(s => (date.Add(current) < s.EndTime && date.Add(end) > s.StartTime));

                if (!hitsBreak && !hitsExisting)
                {
                    validSlots.Add(DateTime.Today.Add(current).ToString("HH:mm"));
                }
                current = current.Add(TimeSpan.FromMinutes(30));
            }

            return Json(validSlots);
        }

        [HttpGet]
        public async Task<IActionResult> GetEligibleProjects(string defenseType)
        {
            var projects = await _context.ProjectGroups.Where(p => p.Status == "Approved").Select(p => new { p.Id, p.GroupCode, p.ProjectTitle }).ToListAsync();
            var marks = await _context.Marks.ToListAsync();
            var schedules = await _context.DefenseSchedules.ToListAsync();

            var eligible = new List<object>();

            foreach (var p in projects)
            {
                bool isEligible = false;
                
                bool alreadyScheduled = schedules.Any(s => s.ProjectGroupId == p.Id && s.DefenseType == defenseType);
                if (alreadyScheduled) continue; 

                if (defenseType == "Proposal")
                {
                    isEligible = true;
                }
                else if (defenseType == "Initial")
                {
                    bool propDone = marks.Any(m => m.ProjectId == p.Id && m.EvaluationType == "Proposal");
                    if (propDone) isEligible = true;
                }
                else if (defenseType == "Midterm")
                {
                    bool initialDone = marks.Any(m => m.ProjectId == p.Id && m.EvaluationType == "Initial");
                    if (initialDone) isEligible = true;
                }
                else if (defenseType == "Final")
                {
                    bool midtermDone = marks.Any(m => m.ProjectId == p.Id && m.EvaluationType == "Midterm");
                    if (midtermDone) isEligible = true;
                }

                if (isEligible) eligible.Add(p);
            }

            return Json(eligible);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ScheduleSingleDefense(string defenseType, int projectId, DateTime date, TimeSpan time, string location)
        {
            int durationMinutes = (defenseType == "Final") ? 45 : 30;
            DateTime startDateTime = date.Date.Add(time);
            DateTime endDateTime = startDateTime.AddMinutes(durationMinutes);

            if (startDateTime.DayOfWeek == DayOfWeek.Saturday || startDateTime.DayOfWeek == DayOfWeek.Sunday)
            { TempData["ErrorMessage"] = "No weekends."; return RedirectToAction(nameof(ScheduleDefense)); }

            bool conflict = await _context.DefenseSchedules.AnyAsync(s => s.Location == location && s.StartTime < endDateTime && s.EndTime > startDateTime);
            if (conflict) { TempData["ErrorMessage"] = "Slot is already taken."; return RedirectToAction(nameof(ScheduleDefense)); }

            bool groupConflict = await _context.DefenseSchedules.AnyAsync(s => s.ProjectGroupId == projectId && s.DefenseType == defenseType);
            if (groupConflict)
            {
                TempData["ErrorMessage"] = $"Group already has a {defenseType} slot.";
                return RedirectToAction(nameof(ScheduleDefense));
            }

            bool reqMet = true;
            if (defenseType == "Initial") reqMet = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Proposal");
            else if (defenseType == "Midterm") reqMet = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Initial");
            else if (defenseType == "Final") reqMet = await _context.Marks.AnyAsync(m => m.ProjectId == projectId && m.EvaluationType == "Midterm");

            if (!reqMet && defenseType != "Proposal")
            {
                TempData["ErrorMessage"] = "Prerequisites not met.";
                return RedirectToAction(nameof(ScheduleDefense));
            }

            var slot = new DefenseSchedule
            {
                DefenseType = defenseType, StartTime = startDateTime, EndTime = endDateTime, Location = location, IsBooked = true, ProjectGroupId = projectId
            };

            _context.DefenseSchedules.Add(slot);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Defense scheduled successfully.";
            return RedirectToAction(nameof(ScheduleDefense));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RescheduleSlot(int id, DateTime newDate, TimeSpan newTime, string location)
        {
            var slot = await _context.DefenseSchedules.FindAsync(id);
            if (slot == null) { TempData["ErrorMessage"] = "Slot not found."; return RedirectToAction(nameof(ScheduleDefense)); }

            DateTime newStart = newDate.Date.Add(newTime);
            int duration = (int)(slot.EndTime - slot.StartTime).TotalMinutes;
            DateTime newEnd = newStart.AddMinutes(duration);

            if (newStart.DayOfWeek == DayOfWeek.Saturday || newStart.DayOfWeek == DayOfWeek.Sunday) 
            { TempData["ErrorMessage"] = "No weekends."; return RedirectToAction(nameof(ScheduleDefense)); }

            if (IsOverlapping(newStart.TimeOfDay, newEnd.TimeOfDay, new TimeSpan(11,0,0), new TimeSpan(11,20,0)) ||
                IsOverlapping(newStart.TimeOfDay, newEnd.TimeOfDay, new TimeSpan(13,0,0), new TimeSpan(14,0,0)) ||
                IsOverlapping(newStart.TimeOfDay, newEnd.TimeOfDay, new TimeSpan(15,40,0), new TimeSpan(16,0,0)))
            { TempData["ErrorMessage"] = "Time overlaps with a break."; return RedirectToAction(nameof(ScheduleDefense)); }

            bool conflict = await _context.DefenseSchedules.AnyAsync(s => s.Id != id && s.Location == location && s.StartTime < newEnd && s.EndTime > newStart);
            if (conflict) { TempData["ErrorMessage"] = "Location overlap."; return RedirectToAction(nameof(ScheduleDefense)); }

            slot.StartTime = newStart;
            slot.EndTime = newEnd;
            slot.Location = location;
            
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Rescheduled successfully.";
            return RedirectToAction(nameof(ScheduleDefense));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSlot(int id)
        {
            var slot = await _context.DefenseSchedules.FindAsync(id);
            if (slot != null) { _context.DefenseSchedules.Remove(slot); await _context.SaveChangesAsync(); TempData["SuccessMessage"] = "Slot deleted."; }
            return RedirectToAction(nameof(ScheduleDefense));
        }

        private bool IsOverlapping(TimeSpan startA, TimeSpan endA, TimeSpan startB, TimeSpan endB)
        {
            return startA < endB && endA > startB;
        }

        // =============================================================
        // 7. FINAL RESULTS & REPORTING (UPDATED)
        // =============================================================
        
        [HttpGet] 
        public async Task<IActionResult> FinalResults() 
        { 
            var results = await GetAggregatedGrades(); 
            return View(results); 
        }

        // --- NEW ACTION: SEND TO HOD ---
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitToHOD(int projectId)
        {
            var project = await _context.ProjectGroups.FindAsync(projectId);
            if (project != null)
            {
                // Status updated so it appears in the HOD Dashboard
                project.Status = "SubmittedToHOD"; 
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = $"Result for {project.GroupCode} sent to HOD.";
            }
            else
            {
                TempData["ErrorMessage"] = "Project not found.";
            }
            return RedirectToAction(nameof(FinalResults));
        }

        [HttpPost] 
        public async Task<IActionResult> ExportGrades() 
        { 
            var results = await GetAggregatedGrades();
            var builder = new StringBuilder();
            builder.AppendLine("Group Code,Title,Supervisor,Total(100),Grade,Status");

            foreach (var r in results)
            {
                string safeTitle = r.ProjectTitle?.Replace(",", " ") ?? "";
                builder.AppendLine($"{r.GroupCode},{safeTitle},{r.SupervisorName},{r.TotalScore},{r.Grade},{r.Status}");
            }

            return File(Encoding.UTF8.GetBytes(builder.ToString()), "text/csv", "Final_Grades.csv");
        }

        private async Task<List<FinalGradeViewModel>> GetAggregatedGrades() 
        { 
            // 1. Fetch Approved, SubmittedToHOD, and SentToExamCentre projects
            // We include SubmittedToHOD so they don't disappear from the list after clicking the button.
            var projects = await _context.ProjectGroups
                .Include(p => p.Supervisor)
                .Where(p => p.Status == "Approved" || p.Status == "SubmittedToHOD" || p.Status == "SentToExamCentre")
                .ToListAsync();

            var allMarks = await _context.Marks.ToListAsync();
            var gradeList = new List<FinalGradeViewModel>();

            foreach (var p in projects)
            {
                var pMarks = allMarks.Where(m => m.ProjectId == p.Id).ToList();

                var vm = new FinalGradeViewModel
                {
                    ProjectId = p.Id,
                    GroupCode = p.GroupCode,
                    ProjectTitle = p.ProjectTitle,
                    SupervisorName = p.Supervisor?.FullName ?? "N/A",
                    Status = p.Status, // Pass status to ViewModel

                    Initial = pMarks.FirstOrDefault(m => m.EvaluationType == "Initial")?.Score ?? 0,
                    Midterm = pMarks.FirstOrDefault(m => m.EvaluationType == "Midterm")?.Score ?? 0,
                    Internal = pMarks.FirstOrDefault(m => m.EvaluationType == "Final_Internal")?.Score ?? 0,
                    External = pMarks.FirstOrDefault(m => m.EvaluationType == "Final_External")?.Score ?? 0,
                    Supervisor = pMarks.FirstOrDefault(m => m.EvaluationType == "Final_Supervisor")?.Score ?? 0,
                    Coordinator = pMarks.FirstOrDefault(m => m.EvaluationType == "Final_Coordinator")?.Score ?? 0
                };
                gradeList.Add(vm);
            }
            return gradeList;
        }
    }
}
