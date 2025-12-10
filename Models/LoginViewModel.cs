using System.ComponentModel.DataAnnotations;

namespace FYP_Group_Project.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Email, Roll No, or Username is required.")]
        [Display(Name = "Email / Roll No / Username")]
        // [EmailAddress]  <--- REMOVE THIS LINE COMPLETELY
        public string Email { get; set; } = ""; 

        [Required(ErrorMessage = "Please enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";
        
        [Display(Name = "Remember me?")]
        public bool RememberMe { get; set; }
    }
}