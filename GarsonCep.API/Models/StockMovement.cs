using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GarsonCep.API.Models
{
    public class StockMovement
    {
        public int Id { get; set; }

        public int StockItemId { get; set; }
        public StockItem? StockItem { get; set; }

        [Required]
        [MaxLength(40)]
        public string MovementType { get; set; } = "Giriş"; // Giriş, Çıkış, Sipariş Düşümü, Sayım

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal RemainingQuantity { get; set; }

        [MaxLength(250)]
        public string Note { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}