using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    public enum NotificationType
    {
        General,            
        Deadline,           
        GroupUpdate,        
        ApprovalRequest,    
        DefenseSchedule,    
        Result              
    }

    [Table("Announcements")] // Explicitly map to table
    public class Announcement
    {
        [Key]
        [Column("announcement_id")] // Maps C# 'Id' to SQL 'announcement_id'
        public int Id { get; set; }

        [Required]
        [Column("title")]
        public string Title { get; set; } = ""; 

        [Required]
        [Column("content")] // Maps C# 'Message' to SQL 'content'
        public string Message { get; set; } = "";

        [Column("created_date")]
        public DateTime CreatedDate { get; set; } = DateTime.Now;

        [Column("expiry_date")]
        public DateTime? ExpiryDate { get; set; } 

        // --- TARGETING LOGIC ---

        [Column("project_group_id")]
        public int? ProjectGroupId { get; set; }
        [ForeignKey("ProjectGroupId")]
        public ProjectGroup? ProjectGroup { get; set; }

        [Column("target_user_id")]
        public int? TargetUserId { get; set; } 
        [ForeignKey("TargetUserId")]
        public ApplicationUser? TargetUser { get; set; }

        [Column("target_role")]
        public string? TargetRole { get; set; } 

        // --- STATUS LOGIC ---
        [Column("notification_type")]
        public NotificationType Type { get; set; } = NotificationType.General;
        
        [Column("related_status_tag")]
        public string? RelatedStatusTag { get; set; } 

        [Column("is_read")]
        public bool IsRead { get; set; } = false;
    }
}