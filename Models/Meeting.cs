using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    [Table("Meetings")]
    public class Meeting
    {
        [Key]
        [Column("meeting_id")]
        public int Id { get; set; }

        [Required]
        [Column("title")]
        public string Title { get; set; } = "";

        [Required]
        [Column("meeting_date")]
        public DateTime MeetingDate { get; set; }

        [Column("location")]
        public string? Location { get; set; }

        [Column("is_completed")]
        public bool IsCompleted { get; set; } = false;

        // --- Relationships ---
        [Column("project_group_id")]
        public int ProjectGroupId { get; set; }
        [ForeignKey("ProjectGroupId")]
        public ProjectGroup? ProjectGroup { get; set; }

        [Column("supervisor_id")]
        public int SupervisorId { get; set; }
        [ForeignKey("SupervisorId")]
        public ApplicationUser? Supervisor { get; set; }
    }
}