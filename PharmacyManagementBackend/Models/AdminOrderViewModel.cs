
namespace PharmacyManagementBackend.Models
{
    public class AdminOrderViewModel
    {
        public int SaleId { get; set; }

        public int UserId { get; set; }

        public string CustomerName { get; set; } = string.Empty;

        public string DeliveryAddress { get; set; } = string.Empty;

        public decimal TotalAmount { get; set; }

        public string OrderStatus { get; set; } = "Pending";

        public List<AdminOrderItemViewModel> Items { get; set; } = new();
    }

    public class AdminOrderItemViewModel
    {
        public int MedicineId { get; set; }

        public string MedicineName { get; set; } = string.Empty;

        public int Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public decimal SubTotal => Quantity * UnitPrice;
    }
}
