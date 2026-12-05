using System.ComponentModel.DataAnnotations.Schema;

namespace GarsonCep.API.Models
{
    public class ProductStockRecipe
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int StockItemId { get; set; }
        public StockItem? StockItem { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal QuantityPerUnit { get; set; } // Örn: 20 (gr/ml) veya 350 (ml)
    }
}