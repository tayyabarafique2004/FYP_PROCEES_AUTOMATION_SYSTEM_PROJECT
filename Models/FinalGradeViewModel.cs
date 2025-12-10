namespace FYP_Group_Project.Models
{
    public class FinalGradeViewModel
    {
        public int ProjectId { get; set; }
        public string GroupCode { get; set; } = string.Empty;
        public string ProjectTitle { get; set; } = string.Empty;
        public string SupervisorName { get; set; } = string.Empty;

        // Marks Components
        public decimal Initial { get; set; }      // 15%
        public decimal Midterm { get; set; }      // 15%
        public decimal Internal { get; set; }     // 15%
        public decimal External { get; set; }     // 15%
        public decimal Supervisor { get; set; }   // 30%
        public decimal Coordinator { get; set; }  // 10%

        // Total
        public decimal TotalScore => Initial + Midterm + Internal + External + Supervisor + Coordinator;
        
        public string Grade
        {
            get
            {
                if (TotalScore >= 85) return "A";
                if (TotalScore >= 80) return "A-";
                if (TotalScore >= 75) return "B+";
                if (TotalScore >= 70) return "B";
                if (TotalScore >= 65) return "B-";
                if (TotalScore >= 60) return "C+";
                if (TotalScore >= 50) return "C";
                return "F";
            }
        }
    }
}