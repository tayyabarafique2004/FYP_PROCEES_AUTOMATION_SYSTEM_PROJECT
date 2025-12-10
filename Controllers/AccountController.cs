using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FYP_Group_Project.Models;
using System.Threading.Tasks;
using System.Linq;
using System;

namespace FYP_Group_Project.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public AccountController(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
        {
            _signInManager = signInManager;
            _userManager = userManager;
        }

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Dashboard", "Student"); 
            }
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (ModelState.IsValid)
            {
                ApplicationUser? user = null;

                // -----------------------------------------------------------
                // 1. TRY FINDING USER (Email, Username, or Roll No)
                // -----------------------------------------------------------
                if (model.Email.Contains("@"))
                {
                    user = await _userManager.FindByEmailAsync(model.Email);
                }
                if (user == null)
                {
                    user = await _userManager.FindByNameAsync(model.Email);
                }
                if (user == null)
                {
                    user = await _userManager.Users.FirstOrDefaultAsync(u => u.RollNo == model.Email);
                }

                // -----------------------------------------------------------
                // 2. AUTHENTICATION & REDIRECTION
                // -----------------------------------------------------------
                if (user != null)
                {
                    if (!user.IsActive)
                    {
                        ModelState.AddModelError(string.Empty, "Your account has been disabled by the Coordinator.");
                        return View(model);
                    }

                    var result = await _signInManager.PasswordSignInAsync(user.UserName, model.Password, model.RememberMe, lockoutOnFailure: false);

                    if (result.Succeeded)
                    {
                        // 1. COORDINATOR
                        if (await _userManager.IsInRoleAsync(user, "Coordinator")) 
                            return RedirectToAction("Dashboard", "Coordinator");

                        // 2. SUPERVISOR
                        if (await _userManager.IsInRoleAsync(user, "Supervisor")) 
                            return RedirectToAction("Dashboard", "Supervisor");
                            
                        // 3. HOD (CRITICAL FIX ADDED)
                        if (await _userManager.IsInRoleAsync(user, "HOD")) 
                            return RedirectToAction("Dashboard", "HOD");

                        // 4. INTERNAL EVALUATOR
                        if (await _userManager.IsInRoleAsync(user, "InternalEvaluator")) 
                            return RedirectToAction("Dashboard", "InternalEvaluator");

                        // 5. EXTERNAL EVALUATOR
                        if (await _userManager.IsInRoleAsync(user, "ExternalEvaluator")) 
                            return RedirectToAction("Dashboard", "ExternalEvaluator");
                        
                        // 6. STUDENT (Standard user)
                        if (await _userManager.IsInRoleAsync(user, "Student"))
                            return RedirectToAction("Dashboard", "Student");
                        
                        // Fallback
                        return RedirectToAction("Dashboard", "Student");
                    }
                }

                ModelState.AddModelError(string.Empty, "Invalid login credentials.");
            }
            return View(model);
        }

        // Logout Action
        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }
    }
}