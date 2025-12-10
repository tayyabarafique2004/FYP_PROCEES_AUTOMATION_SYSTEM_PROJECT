using System;
using System.ComponentModel.DataAnnotations;

namespace FYP_Group_Project.Models
{
    public class ProjectResult
    {
        // Primary Key & Foreign Key to the Project/Submission
        [Key]
        public int ProjectId { get; set; } 
        
        // Raw Scores (Max 100 per component)
        public decimal ScoreProposal { get; set; }
        public decimal ScoreInitial { get; set; }
        public decimal ScoreMidterm { get; set; }
        public decimal ScoreFinalDefense { get; set; }
        public decimal ScoreSupervision { get; set; }
        
        // Calculated Result
        public decimal FinalWeightedScore { get; set; }
        public string FinalLetterGrade { get; set; } 
        public DateTime CalculationDate { get; set; } = DateTime.Now;
    }
}