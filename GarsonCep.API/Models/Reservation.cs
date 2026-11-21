using System;
using System.ComponentModel.DataAnnotations;

namespace GarsonCep.API.Models
{
    public class Reservation
    {
        public int Id { get; set; }

        [Required]
        public int TableId { get; set; }
        public Table? Table { get; set; }

        [Required]
        public DateTime ReservationDate { get; set; }

        [Required]
        [StringLength(500)]
        public string ReservationNote { get; set; } = string.Empty;

        [StringLength(30)]
        public string Status { get; set; } = "Bekliyor"; // Bekliyor, Tamamlandı, İptal Edildi

        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    public class ReservationCreateDto
    {
        public int TableId { get; set; }
        public DateTime ReservationDate { get; set; }
        public string ReservationNote { get; set; } = string.Empty;
        public string? CreatedBy { get; set; }
    }

    public class ReservationInfoDto
    {
        public int Id { get; set; }
        public DateTime ReservationDate { get; set; }
        public string ReservationNote { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? CreatedBy { get; set; }
    }
}