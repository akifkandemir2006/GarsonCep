using System.ComponentModel.DataAnnotations;

namespace GarsonCep.API.Models
{
    public class OrderItem
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; } // Birim fiyat alanı
        public string? Note { get; set; }      // Ürüne özel not alanı
        public int? DailyMenuPackageId { get; set; }
        public DailyMenuPackage? DailyMenuPackage { get; set; }

        [MaxLength(150)]
        public string? DailyMenuPackageTitle { get; set; }
    }
}