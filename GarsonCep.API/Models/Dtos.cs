namespace GarsonCep.API.Models
{
    public class TableUpdateDto
    {
        public string Status { get; set; } = "Dolu";
        public decimal AddedTotal { get; set; }
    }

    public class OrderCreateDto
    {
        public int TableId { get; set; }
        public string TableNumber { get; set; } = string.Empty;
        public string WaiterName { get; set; } = string.Empty;

        // Servis katmanının beklediği ürün listesi ve öğe tanımı
        public List<OrderItemDto> Items { get; set; } = new();
    }

    public class OrderItemDto
    {
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public string? Note { get; set; } // Ürüne özel not alanı
    }

    public class OrderStatusUpdateDto
    {
        public string Status { get; set; } = string.Empty;
    }
}