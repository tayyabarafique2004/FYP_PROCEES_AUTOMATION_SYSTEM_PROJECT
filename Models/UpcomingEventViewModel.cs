using System;

namespace FYP_Group_Project.Models
{
    public class UpcomingEventViewModel
    {
        public string Title { get; set; } = "";
        public string EventType { get; set; } = ""; // "Meeting" or "Defense"
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; } // Nullable for meetings
        public string Location { get; set; } = "";
        public string Status { get; set; } = "";
    }
}