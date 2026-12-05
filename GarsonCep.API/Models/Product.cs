using System.ComponentModel.DataAnnotations.Schema;

namespace GarsonCep.API.Models
{
    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty; // Örn: Adana Kebap, Türk Kahvesi
        public decimal Price { get; set; }
        public string Category { get; set; } = string.Empty; // Örn: Yemekler, İçecekler
        public bool IsAvailable { get; set; } = true; // Ürün stokta var mı?
        public int? StockItemId { get; set; }
        public StockItem? StockItem { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal StockConsumptionPerUnit { get; set; } = 0;
    }
}