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
        public decimal UnitPrice { get; set; } // <-- Hata veren 1. alan eklendi
        public string? Note { get; set; }       // <-- Hata veren 2. alan eklendi
    }
}