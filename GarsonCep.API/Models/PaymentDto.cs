namespace GarsonCep.API.Models
{
    public class PaymentDto
    {
        public int TableId { get; set; }
        public decimal PaidAmount { get; set; } // Ödenen tutar
        public string PaymentType { get; set; } = "Nakit"; // Ödeme türü (Nakit, Kredi Kartı vb.)

        // Eğer belirli sipariş ID'lerine göre ödeme alınacaksa opsiyonel olarak kullanılabilir
        public List<int> OrderIds { get; set; } = new();
    }
}