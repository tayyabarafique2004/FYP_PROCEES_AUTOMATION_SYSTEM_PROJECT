using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace FYP_Group_Project.Models
{
    public class SupervisorApplicationViewModel
    {
        [Required]
        // FIX: Changed from string to int
        public int SupervisorId { get; set; }

        [Required(ErrorMessage = "Project Title is required")]
        public string Title { get; set; } = "";

        [Required(ErrorMessage = "Domain is required")]
        public string Domain { get; set; } = "";

        [Required(ErrorMessage = "Framework/Technology is required")]
        public string Framework { get; set; } = "";

        [Required(ErrorMessage = "Please upload your proposal document")]
        public IFormFile ProposalDocument { get; set; } = null!;
    }
}