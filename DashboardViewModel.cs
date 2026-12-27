using System.Collections.Generic;

namespace PharmacyManagementBackend.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalUsers { get; set; }

        public int TotalMedicines { get; set; }

        public int TotalSuppliers { get; set; }

        public int TotalSales { get; set; }

        public List<LowStockMedicine> LowStockMedicines { get; set; } = new();

        public List<RecentSale> RecentSales { get; set; } = new();
    }

    public class LowStockMedicine
    {
        public int MedicineId { get; set; }

        public string Name { get; set; } = "";

        public int StockQuantity { get; set; }
    }

    public class RecentSale
    {
        public int SaleId { get; set; }

        public string CustomerName { get; set; } = "";

        public decimal TotalAmount { get; set; }
    }
}