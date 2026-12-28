using System.ComponentModel.DataAnnotations;

namespace PharmacyManagementBackend.Models
{
    public class SaleViewModel
    {
        public int SaleId { get; set; }

        [Required(ErrorMessage = "Customer name is required.")]
        public string CustomerName { get; set; } = string.Empty;

        public string DeliveryAddress { get; set; } = string.Empty;

        public decimal TotalAmount { get; set; }

        public List<SaleItemViewModel> Items { get; set; } = new();
    }
}