using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    public class Deliverable
    {
        [Key]
        public int Id { get; set; }

        public int ProjectGroupId { get; set; }
        [ForeignKey("ProjectGroupId")]
        public ProjectGroup ProjectGroup { get; set; } = null!;

        // --- NEW PROPERTIES ADDED ---
        public string Title { get; set; } = "Untitled Deliverable"; 
        public DateTime SubmissionDate { get; set; } = DateTime.Now;
        // ----------------------------

        public string StageType { get; set; } = "Proposal"; // Proposal, SRS, SDS, Code
        public string FilePath { get; set; } = "";
        public string Status { get; set; } = "Pending"; // Pending, Approved, Rejected, Revision Required
        
        public string? SupervisorComments { get; set; }
    }
}