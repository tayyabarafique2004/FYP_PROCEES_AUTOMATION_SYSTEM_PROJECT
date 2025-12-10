using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    [Table("StageSettings")]
    public class StageSetting
    {
        [Key]
        [Column("id")]
        public int Id { get; set; }

        [Required]
        [Column("stage_name")]
        public string StageName { get; set; } = ""; // Proposal, SRS, Defense, Thesis

        [Column("deadline")]
        public DateTime? Deadline { get; set; }

        [Column("template_file_url")]
        public string? TemplateUrl { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; }
    }
}