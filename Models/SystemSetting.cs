using System.ComponentModel.DataAnnotations;

namespace FYP_Group_Project.Models
{
    public class SystemSetting
    {
        [Key]
        public int Id { get; set; } = 1; // Use ID 1 for simplicity (single settings row)

        // Date set by Coordinator
        public DateTime? ProposalSubmissionDeadline { get; set; }
        
        [Required]
        // Default set to 3 as requested
        public int MaxGroupQuota { get; set; } = 3; 
    }
}