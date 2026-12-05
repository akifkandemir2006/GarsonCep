namespace GarsonCep.API.Models
{
    public class DailyMenuPackageItem
    {
        public int Id { get; set; }

        public int DailyMenuPackageId { get; set; }
        public DailyMenuPackage? DailyMenuPackage { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; } = 1;
    }
}