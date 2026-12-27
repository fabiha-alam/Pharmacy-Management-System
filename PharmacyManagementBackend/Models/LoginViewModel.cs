
using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class LoginViewModel
    {
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Enter a valid email address.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Password is required.")]
        [MinLength(8, ErrorMessage = "Password must be at least 8 characters.")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Role is required.")]
        [RegularExpression("^(Manager|Pharmacist|Cashier)$", ErrorMessage = "Select a valid role.")]
        public string Role { get; set; } = "Cashier";
    }
}
