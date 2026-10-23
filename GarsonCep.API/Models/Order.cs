namespace GarsonCep.API.Models
{
    public class Order
    {
        public int Id { get; set; }
        public int TableId { get; set; }
        public Table? Table { get; set; }

        public int WaiterId { get; set; }
        public User? Waiter { get; set; }

        // Durum: Pending (Bekliyor), Ready (Hazır), Delivered (Teslim Edildi)
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<OrderItem> OrderItems { get; set; } = new();
    }

    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public string? Note { get; set; } // Örn: "Az pişmiş, bol soğanlı"
    }
}