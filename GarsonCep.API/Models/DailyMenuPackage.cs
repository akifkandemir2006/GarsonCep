using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GarsonCep.API.Models
{
    public class DailyMenuPackage
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal PackagePrice { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<DailyMenuPackageItem> Items { get; set; } = new List<DailyMenuPackageItem>();
    }
}