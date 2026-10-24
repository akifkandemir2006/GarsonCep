using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuthController(AppDbContext context)
        {
            _context = context;
        }

        // Dto: Giriş isteği için dışarıdan alacağımız model
        public class LoginDto
        {
            public string? Username { get; set; }
            public string? Password { get; set; }
            public string? PinCode { get; set; }
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto model)
        {
            User? user = null;

            // Eğer PIN kodu ile giriş yapılıyorsa
            if (!string.IsNullOrEmpty(model.PinCode))
            {
                user = await _context.Users
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(u => u.PinCode == model.PinCode && u.IsActive);
            }
            // Normal kullanıcı adı ve şifre ile giriş yapılıyorsa
            else if (!string.IsNullOrEmpty(model.Username) && !string.IsNullOrEmpty(model.Password))
            {
                user = await _context.Users
                    .Include(u => u.Role)
                    .FirstOrDefaultAsync(u => u.Username == model.Username && u.PasswordHash == model.Password && u.IsActive);
            }

            if (user == null)
            {
                return Unauthorized(new { message = "Kullanıcı adı, şifre veya PIN kodu hatalı!" });
            }

            // Başarılı giriş
            return Ok(new
            {
                message = "Giriş başarılı",
                userId = user.Id,
                fullName = user.FullName,
                role = user.Role?.Name
            });
        }
    }
}