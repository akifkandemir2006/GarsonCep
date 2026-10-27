using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;
using GarsonCep.API.Models;

namespace GarsonCep.API.Controllers
{
    public class LoginDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuthController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.Password))
                return BadRequest(new { message = "Lütfen kullanıcı adı ve şifre giriniz." });

            var inputUsername = dto.Username.Trim();
            var inputPassword = dto.Password.Trim();

            User? user = null;

            try
            {
                // Şema veya migration çakışmalarını tamamen atlamak için ham SQL ile kullanıcıyı çekiyoruz
                user = await _context.Users
                    .FromSqlRaw("SELECT * FROM Users WHERE Username = {0} AND IsActive = 1", inputUsername)
                    .FirstOrDefaultAsync();

                // Eğer tam eşleşme olmazsa, büyük/küçük harf duyarsız tüm aktif kullanıcıları getirip C# tarafında buluyoruz
                if (user == null)
                {
                    var allUsers = await _context.Users
                        .FromSqlRaw("SELECT * FROM Users WHERE IsActive = 1")
                        .ToListAsync();

                    user = allUsers.FirstOrDefault(u => u.Username.Equals(inputUsername, StringComparison.OrdinalIgnoreCase));
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Veritabanı bağlantı hatası: " + ex.Message });
            }

            if (user == null || user.PasswordHash != inputPassword)
            {
                return BadRequest(new { message = "Kullanıcı adı veya şifre hatalı." });
            }

            // Rol adını güvenli bir şekilde sorguluyoruz
            string roleName = "Garson";
            if (user.RoleId > 0)
            {
                var role = await _context.Roles.FindAsync(user.RoleId);
                if (role != null)
                {
                    roleName = role.Name;
                }
            }

            return Ok(new
            {
                id = user.Id,
                username = user.Username,
                fullName = user.FullName,
                role = roleName
            });
        }
    }
}