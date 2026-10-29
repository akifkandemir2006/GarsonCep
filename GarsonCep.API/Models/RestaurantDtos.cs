namespace GarsonCep.API.Models
{
    public class ServiceResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class PaymentResultDto
    {
        public bool Success { get; set; }
        public decimal RemainingAmount { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class PayOrdersDto
    {
        public int TableId { get; set; }
        public List<int> OrderIds { get; set; } = new();
        public string PaymentType { get; set; } = string.Empty;
    }
}