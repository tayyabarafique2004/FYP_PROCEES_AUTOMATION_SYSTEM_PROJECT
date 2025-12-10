using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Collections.Generic;

namespace FYP_Group_Project.Models
{
    [Table("Projects")]
    public class ProjectGroup
    {
        // --- BASIC GROUP INFO ---
        [Key]
        [Column("project_id")]
        public int Id { get; set; }

        [Required]
        [Column("join_code")]
        public string GroupCode { get; set; } = null!;

        [Column("is_group_locked")]
        public bool IsLocked { get; set; } = false;

        [Column("current_stage")]
        public string CurrentStage { get; set; } = "1_Proposal"; 
        
        [Column("created_by_id")]
        public int CreatedById { get; set; }

        // --- PROJECT DETAILS ---
        [Column("title")] 
        public string? ProjectTitle { get; set; }

        [Column("project_domain")]
        public string? ProjectDomain { get; set; }

        [Column("project_framework")]
        public string? ProjectFramework { get; set; }

        // --- STATUS FLAGS ---
        [Column("status_proposal")]
        public string Status { get; set; } = "Pending";

        [Column("status_srs")]
        public string StatusSRS { get; set; } = "Locked";

        [Column("status_defense")]
        public string StatusDefense { get; set; } = "Locked";

        [Column("status_thesis")]
        public string StatusThesis { get; set; } = "Locked";

        // --- RELATIONSHIPS & REMARKS ---
        [Column("supervisor_id")]
        public int? SupervisorId { get; set; }
        [ForeignKey("SupervisorId")]
        public ApplicationUser? Supervisor { get; set; }

        public List<GroupMember> GroupMembers { get; set; } = new List<GroupMember>();
        
        [Column("supervisor_remarks")]
        public string? SupervisorRemarks { get; set; }

        // --- DOCUMENT URLS (Keep as string?) ---
        [Column("proposal_doc_url")]
        public string? ProposalDocumentUrl { get; set; } 

        [Column("srs_doc_url")]
        public string? SrsDocumentUrl { get; set; }

        [Column("defense_doc_url")]
        public string? DefenseDocumentUrl { get; set; }

        [Column("thesis_doc_url")]
        public string? ThesisDocumentUrl { get; set; }

        // --- EVALUATION & MARKS (CRITICAL FIX: Changed to nullable decimal? to handle DB NULLs) ---
        [Column("Marks_Proposal")]
        public decimal? MarksProposal { get; set; }

        [Column("Marks_SRS")]
        public decimal? MarksSRS { get; set; }

        [Column("Marks_Defense")]
        public decimal? MarksDefense { get; set; }

        [Column("Marks_Thesis")]
        public decimal? MarksThesis { get; set; }

        [Column("Evaluator_Internal_Id")]
        public int? InternalEvaluatorId { get; set; }

        [Column("Evaluator_External_Id")]
        public int? ExternalEvaluatorId { get; set; }
    }
}