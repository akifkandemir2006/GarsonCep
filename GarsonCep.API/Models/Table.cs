namespace GarsonCep.API.Models
{
    public class Table
    {
        public int Id { get; set; }
        public string TableNumber { get; set; } = string.Empty; // Örn: "Masa 1", "Bahçe 3"
        public string Status { get; set; } = "Boş"; // Boş, Dolu, Rezerve
        public decimal CurrentTotal { get; set; } = 0; // Masanın anlık hesap toplamı
    }
}