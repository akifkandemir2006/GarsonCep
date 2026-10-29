namespace GarsonCep.API.Models
{
    public class PaymentDto
    {
        public int TableId { get; set; }
        public decimal PaidAmount { get; set; } // Ödenen tutar
        public string PaymentType { get; set; } = "Nakit"; // Nakit, Kredi Kartı vb.
    }
}