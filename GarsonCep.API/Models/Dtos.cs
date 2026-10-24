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
        public string ItemsDescription { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public string WaiterName { get; set; } = string.Empty;
    }

    public class OrderStatusUpdateDto
    {
        public string Status { get; set; } = string.Empty;
    }
}