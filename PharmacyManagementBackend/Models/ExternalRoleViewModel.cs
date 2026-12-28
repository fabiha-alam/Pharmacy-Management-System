using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class ExternalRoleViewModel
    {
        [Required(ErrorMessage = "Please select your role.")]
        [RegularExpression(
            "^(Pharmacist|Customer|Cashier)$",
            ErrorMessage = "Please select a valid role.")]
        public string Role { get; set; } = string.Empty;
    }
}
