namespace GarsonCep.API.Models
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string PinCode { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true; // <-- Bu satırı ekleyin
        public int RoleId { get; set; }
        public Role? Role { get; set; }
    }
}