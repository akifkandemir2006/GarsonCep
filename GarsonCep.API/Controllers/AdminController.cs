using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AdminController : ControllerBase
    {
        private readonly AppDbContext _context;

        // Tek ve doğru constructor (Bağımlılık Enjeksiyonu)
        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        // --- 1. PERSONEL YÖNETİMİ ---

        // Personel Listeleme
        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .Include(u => u.Role)
                .Select(u => new {
                    u.Id,
                    u.Username,
                    u.FullName,
                    u.PinCode,
                    role = u.Role != null ? u.Role.RoleName : "Rol Yok",
                    u.RoleId,
                    u.IsActive
                })
                .ToListAsync();

            return Ok(users);
        }

        // Yeni Personel Ekleme Dto
        public class CreateUserDto
        {
            public string Username { get; set; } = string.Empty;
            public string Password { get; set; } = string.Empty;
            public string FullName { get; set; } = string.Empty;
            public string? PinCode { get; set; }
            public int RoleId { get; set; } // 1: Admin, 2: Garson, 3: Barista
        }

        // Yeni Personel Ekle
        [HttpPost("users/add")]
        public async Task<IActionResult> AddUser([FromBody] CreateUserDto model)
        {
            var existingUser = await _context.Users.FirstOrDefaultAsync(u => u.Username == model.Username);
            if (existingUser != null)
            {
                return BadRequest(new { message = "Bu kullanıcı adı zaten kullanımda!" });
            }

            var newUser = new User
            {
                Username = model.Username,
                PasswordHash = model.Password,
                FullName = model.FullName,
                PinCode = model.PinCode,
                RoleId = model.RoleId,
                IsActive = true
            };

            _context.Users.Add(newUser);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel başarıyla eklendi.", userId = newUser.Id });
        }

        // Personel Güncelleme Dto (Şifre ve Bilgi Düzenleme)
        public class UpdateUserDto
        {
            public string FullName { get; set; } = string.Empty;
            public string? Password { get; set; } // Boş bırakılırsa şifre değiştirilmez
            public string? PinCode { get; set; }
            public int RoleId { get; set; }
            public bool IsActive { get; set; }
        }

        // Personel Güncelle
        [HttpPut("users/update/{id}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto model)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound(new { message = "Personel bulunamadı." });

            user.FullName = model.FullName;

            // Eğer yeni bir şifre girildiyse güncelle
            if (!string.IsNullOrEmpty(model.Password))
            {
                user.PasswordHash = model.Password;
            }

            user.PinCode = model.PinCode;
            user.RoleId = model.RoleId;
            user.IsActive = model.IsActive;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel bilgileri başarıyla güncellendi." });
        }

        // Personeli Silme
        [HttpDelete("users/delete/{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return NotFound("Personel bulunamadı.");

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel sistemden silindi." });
        }


        // --- 2. CİRO VE FİNANSAL RAPORLAR ---

        [HttpGet("reports/turnover")]
        public async Task<IActionResult> GetTurnoverReport()
        {
            decimal totalTurnover = await _context.Tables.SumAsync(t => t.CurrentTotal);
            var activeTablesCount = await _context.Tables.CountAsync(t => t.Status == "Dolu");
            var totalTablesCount = await _context.Tables.CountAsync();
            var deliveredOrdersCount = await _context.Orders.CountAsync(o => o.Status == "Delivered");

            return Ok(new
            {
                totalTurnover = totalTurnover,
                totalTables = totalTablesCount,
                activeTables = activeTablesCount,
                completedOrders = deliveredOrdersCount
            });
        }
    }
}