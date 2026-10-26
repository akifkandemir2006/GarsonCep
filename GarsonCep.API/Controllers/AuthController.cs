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

            // Kullanıcı adı karşılaştırmasını büyük/küçük harf duyarsız (ToLower) ve boşluklardan arındırarak yapıyoruz
            var inputUsername = dto.Username.Trim().ToLower();
            var inputPassword = dto.Password.Trim();

            var user = await _context.Users
                .Include(u => u.Role)
                .FirstOrDefaultAsync(u => u.Username.ToLower() == inputUsername && u.IsActive);

            if (user == null || user.PasswordHash != inputPassword)
            {
                return BadRequest(new { message = "Kullanıcı adı veya şifre hatalı." });
            }

            return Ok(new
            {
                id = user.Id,
                username = user.Username,
                fullName = user.FullName,
                role = user.Role != null ? user.Role.Name : "Garson"
            });
        }
    }
}