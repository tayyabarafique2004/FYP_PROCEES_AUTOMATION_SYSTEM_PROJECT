using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    public class ApplicationUser : IdentityUser<int>
    {
        [Column("full_name")]
        public string FullName { get; set; } = "";

        [Column("department")]
        public string? Department { get; set; }

        [Column("program")]
        public string? Program { get; set; }

        [Column("roll_no")]
        public string? RollNo { get; set; }

        // --- ADD THIS BACK TO FIX THE ERROR ---
        [Column("role")] 
        public string? Role { get; set; } 
        // -------------------------------------

        // New fields for User Admin feature
        [Column("EvaluatorType")]
        public string? EvaluatorType { get; set; } 

        [Column("IsActive")]
        public bool IsActive { get; set; } = true;
    }
}