
using System;
using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class Medicine
    {
        public int MedicineId { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        public string? GenericName { get; set; }

        public string? Category { get; set; }

        [Range(0, double.MaxValue)]
        public decimal UnitPrice { get; set; }

        [Range(0, int.MaxValue)]
        public int StockQuantity { get; set; }

        public DateTime? ExpiryDate { get; set; }

        public DateTime? CreatedAt { get; set; }

        // Medicine image URL
        [StringLength(500)]
        public string? ImageUrl { get; set; }
    }
}
