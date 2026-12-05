using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GarsonCep.API.Models
{
    public class StockItem
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string Unit { get; set; } = "Adet"; // Adet, Kg, Lt, Paket vb.

        [Column(TypeName = "decimal(18,2)")]
        public decimal CurrentQuantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CriticalLevel { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitCost { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        public ICollection<StockMovement> Movements { get; set; } = new List<StockMovement>();
    }
}