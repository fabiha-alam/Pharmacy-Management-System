using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class PurchaseViewModel
    {
        [Required]
        public int SupplierId { get; set; }

        public List<PurchaseItem> Items { get; set; } = new();
    }
}