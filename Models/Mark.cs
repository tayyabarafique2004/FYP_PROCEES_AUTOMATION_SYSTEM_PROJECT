using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    public class Mark
    {
        [Key]
        public int Id { get; set; }

        public int ProjectId { get; set; }
        [ForeignKey("ProjectId")]
        public ProjectGroup? Project { get; set; }

        public int? EvaluatorId { get; set; }
        [ForeignKey("EvaluatorId")]
        public ApplicationUser? Evaluator { get; set; }

        [Required]
        public string EvaluationType { get; set; } = string.Empty; 
        // Types: "Initial", "Midterm", "Final_Internal", "Final_External", "Final_Supervisor", "Final_Coordinator"

        public decimal Score { get; set; }
        public decimal TotalMarks { get; set; }
        
        public bool IsLocked { get; set; } = false;
        public DateTime DateGraded { get; set; } = DateTime.Now;
    }
}