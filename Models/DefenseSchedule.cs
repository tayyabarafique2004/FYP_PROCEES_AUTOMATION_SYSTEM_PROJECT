using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    public class DefenseSchedule
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public DateTime StartTime { get; set; }

        [Required]
        public DateTime EndTime { get; set; }

        [Required]
        public string DefenseType { get; set; } = "Initial"; 
        // Values: "Initial", "Midterm", "Final", "Redefense"

        public string Location { get; set; } = "Main Hall";

        public bool IsBooked { get; set; } = false;

        // Optional: Link to a project group once booked
        public int? ProjectGroupId { get; set; }
        [ForeignKey("ProjectGroupId")]
        public ProjectGroup? ProjectGroup { get; set; }
    }
}