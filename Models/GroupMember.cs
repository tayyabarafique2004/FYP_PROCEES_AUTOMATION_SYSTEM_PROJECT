using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FYP_Group_Project.Models
{
    [Table("Group_Members")]
    public class GroupMember
    {
        [Key]
        [Column("member_id")]
        public int Id { get; set; }

        [Column("project_id")]
        public int ProjectId { get; set; }
        [ForeignKey("ProjectId")]
        public ProjectGroup ProjectGroup { get; set; } = null!;
        
        [Column("student_id")]
        public int StudentId { get; set; }
        [ForeignKey("StudentId")]
        public ApplicationUser Student { get; set; } = null!;

        [Column("is_leader")]
        public bool IsLeader { get; set; } = false;
    }
}