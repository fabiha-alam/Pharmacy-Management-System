using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class SaleItemViewModel
    {
        public int MedicineId { get; set; }

        public string MedicineName { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1.")]
        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public int StockQuantity { get; set; }

        public decimal SubTotal => Quantity * UnitPrice;
    }
}