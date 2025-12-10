
using System;

namespace FYP_Group_Project.Models
{
    public class MeetingViewModel
    {
        public int MeetingId { get; set; } // Used for data-id in the view
        public DateTime MeetingDate { get; set; }
        public TimeSpan MeetingTime { get; set; } // CRITICAL: View needs this property for time formatting
        public string Topic { get; set; } = string.Empty;
        public string GroupName { get; set; } = string.Empty; 
        public string Agenda { get; set; } = string.Empty;     
        public string Location { get; set; } = string.Empty;   
        public string Status { get; set; } = string.Empty;     
    }
}