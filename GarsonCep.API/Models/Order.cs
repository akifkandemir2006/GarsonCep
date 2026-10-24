using System;
using System.Collections.Generic;

namespace GarsonCep.API.Models
{
    public class Order
    {
        public int Id { get; set; }
        public int TableId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string Status { get; set; } = "Hazırlanıyor";

        public int? WaiterId { get; set; }
        public User? Waiter { get; set; } // EF Core ilişki desteği

        public string? WaiterName { get; set; }
        public string? ItemsDescription { get; set; }

        // Yeni Eklenen Alan: Sipariş İptal Nedeni
        public string? CancelReason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<OrderItem> OrderItems { get; set; } = new();
    }
}