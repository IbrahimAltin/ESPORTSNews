using System.ComponentModel.DataAnnotations;

namespace ESPORTSNews.Models
{
    public class User
    {
        public int Id { get; set; }

        [Required]
        public string Username { get; set; }

        [Required]
        public string FullName { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; }

        [Required]
        [Phone]
        public string PhoneNumber { get; set; }

        [Required]
        public string Password { get; set; }  // Not: Şifreler düz metin olarak saklanmamalıdır!

        public DateTime EnrollmentDate { get; set; }
    }
}
