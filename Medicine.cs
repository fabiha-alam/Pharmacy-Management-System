
using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class Medicine
    {
        public int MedicineId { get; set; }

        [Required(ErrorMessage = "Medicine name is required.")]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(100)]
        public string? GenericName { get; set; }

        [StringLength(100)]
        public string? Category { get; set; }

        [Required]
        [Range(0.01, 1000000)]
        public decimal UnitPrice { get; set; }

        [Required]
        [Range(0, 1000000)]
        public int StockQuantity { get; set; }

        public DateTime? ExpiryDate { get; set; }

        public DateTime? CreatedAt { get; set; }

        [StringLength(500)]
        public string? ImageUrl { get; set; }
    }
}
