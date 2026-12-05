using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;
using GarsonCep.API.Models;

namespace GarsonCep.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AdminController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AdminController(AppDbContext context)
        {
            _context = context;
        }

        // 1. ÖZET DÖNEMSEL CİRO VE GENEL İSTATİSTİKLER
        [HttpGet("dashboard-summary")]
        public async Task<IActionResult> GetDashboardSummary()
        {
            var today = DateTime.Today;
            var startOfWeek = today.AddDays(-(int)today.DayOfWeek + (int)DayOfWeek.Monday);

            var closedOrders = await _context.Orders
                .Where(o => o.Status == "Kapatıldı")
                .ToListAsync();

            var dailyTurnover = closedOrders
                .Where(o => o.CreatedAt.Date == today)
                .Sum(o => o.TotalAmount);

            var weeklyTurnover = closedOrders
                .Where(o => o.CreatedAt.Date >= startOfWeek)
                .Sum(o => o.TotalAmount);

            var todayOrderCount = closedOrders.Count(o => o.CreatedAt.Date == today);

            var cancelledOrdersCount = await _context.Orders
                .CountAsync(o => o.Status == "İptal Edildi" && o.CreatedAt.Date == today);

            return Ok(new
            {
                DailyTurnover = dailyTurnover,
                WeeklyTurnover = weeklyTurnover,
                TodayOrderCount = todayOrderCount,
                TodayCancelledCount = cancelledOrdersCount
            });
        }

        // 2. PERSONEL PERFORMANS RAPORU (Hangi garson kaç sipariş aldı, ne kadar ciro getirdi)
        [HttpGet("staff-performance")]
        public async Task<IActionResult> GetStaffPerformance()
        {
            var today = DateTime.Today;

            var performance = await _context.Orders
                .Where(o => o.Status == "Kapatıldı" && o.CreatedAt.Date == today)
                .GroupBy(o => o.WaiterName)
                .Select(g => new
                {
                    WaiterName = g.Key ?? "Bilinmiyor",
                    TotalOrders = g.Count(),
                    TotalRevenue = g.Sum(o => o.TotalAmount)
                })
                .OrderByDescending(x => x.TotalRevenue)
                .ToListAsync();

            return Ok(performance);
        }

        // 3. İPTAL EDİLEN SİPARİŞLER VE NEDENLERİ
        [HttpGet("cancelled-orders")]
        public async Task<IActionResult> GetCancelledOrders()
        {
            var cancelledOrders = await _context.Orders
                .Where(o => o.Status == "İptal Edildi")
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new
                {
                    o.Id,
                    o.TableNumber,
                    o.WaiterName,
                    o.ItemsDescription,
                    o.TotalAmount,
                    o.CancelReason,
                    o.CreatedAt
                })
                .ToListAsync();

            return Ok(cancelledOrders);
        }

        // 4. PERSONEL LİSTELEME (Kayıt tarihi ile birlikte)
        [HttpGet("users")]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .Include(u => u.Role)
                .Where(u => u.IsActive)
                .Select(u => new
                {
                    u.Id,
                    u.Username,
                    u.FullName,
                    RoleName = u.Role != null ? u.Role.Name : "Rol Yok",
                    u.RoleId,
                    u.CreatedAt
                })
                .ToListAsync();

            return Ok(users);
        }

        // 5. YENİ PERSONEL EKLEME (Otomatik CreatedAt ataması ile)
        [HttpPost("users")]
        public async Task<IActionResult> AddUser([FromBody] CreateUserDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.FullName))
                return BadRequest(new { message = "Kullanıcı adı ve ad soyad zorunludur." });

            var exists = await _context.Users.AnyAsync(u => u.Username == dto.Username);
            if (exists)
                return BadRequest(new { message = "Bu kullanıcı adı zaten kullanılıyor." });

            var user = new User
            {
                Username = dto.Username,
                FullName = dto.FullName,
                PasswordHash = dto.Password,
                PinCode = dto.PinCode,
                RoleId = dto.RoleId,
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel başarıyla eklendi." });
        }

        // 6. PERSONELİ DÜZENLEME (Güncelleme)
        [HttpPut("users/{id}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrWhiteSpace(dto.FullName))
                return BadRequest(new { message = "Kullanıcı adı ve ad soyad zorunludur." });

            var user = await _context.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { message = "Personel bulunamadı." });

            var exists = await _context.Users.AnyAsync(u => u.Username == dto.Username && u.Id != id);
            if (exists)
                return BadRequest(new { message = "Bu kullanıcı adı zaten başka bir personel tarafından kullanılıyor." });

            user.Username = dto.Username;
            user.FullName = dto.FullName;
            user.RoleId = dto.RoleId;

            if (!string.IsNullOrWhiteSpace(dto.Password))
            {
                user.PasswordHash = dto.Password;
            }

            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel başarıyla güncellendi." });
        }

        // 7. PERSONEL SİLME (Pasife Alma)
        [HttpDelete("users/{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null)
                return NotFound(new { message = "Personel bulunamadı." });

            user.IsActive = false;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Personel silindi." });
        }

        // 8. MENÜYE ÜRÜN EKLEME
        [HttpPost("products")]
        public async Task<IActionResult> AddProduct([FromBody] CreateProductDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Name) || dto.Price <= 0)
                return BadRequest(new { message = "Geçerli bir ürün adı ve fiyat giriniz." });

            var product = new Product
            {
                Name = dto.Name,
                Category = dto.Category,
                Price = dto.Price
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Ürün menüye eklendi." });
        }

        // 9. MENÜDEN ÜRÜN SİLME
        [HttpDelete("products/{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
                return NotFound(new { message = "Ürün bulunamadı." });

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Ürün menüden kaldırıldı." });
        }

        // 10. YENİ MASA EKLEME (Admin Paneli İçin)
        [HttpPost("tables")]
        public async Task<IActionResult> AddTable([FromBody] TableDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.TableNumber))
                return BadRequest(new { message = "Masa numarası/adı boş olamaz." });

            var exists = await _context.Tables.AnyAsync(t => t.TableNumber == dto.TableNumber);
            if (exists)
                return BadRequest(new { message = "Bu masa numarası zaten kayıtlı." });

            var table = new Table
            {
                TableNumber = dto.TableNumber,
                Status = "Boş"
            };

            _context.Tables.Add(table);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Masa başarıyla eklendi.", table });
        }

        // 11. MASAYI SİLME (Admin Paneli İçin)
        [HttpDelete("tables/{id}")]
        public async Task<IActionResult> DeleteTable(int id)
        {
            var table = await _context.Tables.FindAsync(id);
            if (table == null)
                return NotFound(new { message = "Masa bulunamadı." });

            var hasActiveOrders = await _context.Orders
                .AnyAsync(o => o.TableId == id && o.Status != "Kapatıldı" && o.Status != "İptal Edildi");

            if (hasActiveOrders)
                return BadRequest(new { message = "Üzerinde aktif sipariş/hesap bulunan masa silinemez!" });

            _context.Tables.Remove(table);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Masa başarıyla silindi." });
        }

        // 12. MASAYI DÜZENLEME (Güncelleme)
        [HttpPut("tables/{id}")]
        public async Task<IActionResult> UpdateTable(int id, [FromBody] TableDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.TableNumber))
                return BadRequest(new { message = "Masa numarası/adı boş olamaz." });

            var table = await _context.Tables.FindAsync(id);
            if (table == null)
                return NotFound(new { message = "Masa bulunamadı." });

            var exists = await _context.Tables.AnyAsync(t => t.TableNumber == dto.TableNumber && t.Id != id);
            if (exists)
                return BadRequest(new { message = "Bu masa numarası zaten kayıtlı." });

            table.TableNumber = dto.TableNumber;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Masa başarıyla güncellendi.", table });
        }

        // 13. GÜNÜN MENÜSÜ PAKETLERİNİ LİSTELEME
        [HttpGet("daily-menu")]
        public async Task<IActionResult> GetAllDailyMenuPackagesForAdmin()
        {
            var packages = await _context.DailyMenuPackages
                .AsNoTracking()
                .Where(p => p.IsActive)
                .Include(p => p.Items)
                    .ThenInclude(i => i.Product)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new
                {
                    p.Id,
                    p.Title,
                    p.Description,
                    p.PackagePrice,
                    p.IsActive,
                    p.CreatedAt,
                    Items = p.Items.Select(i => new
                    {
                        i.Id,
                        i.ProductId,
                        ProductName = i.Product != null ? i.Product.Name : "Ürün",
                        i.Quantity
                    }).ToList()
                })
                .ToListAsync();

            return Ok(packages);
        }

        // 14. GÜNÜN MENÜSÜ PAKETİ OLUŞTURMA
        [HttpPost("daily-menu")]
        public async Task<IActionResult> CreateDailyMenuPackage([FromBody] CreateDailyMenuPackageDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title) || dto.PackagePrice <= 0)
                return BadRequest(new { message = "Paket başlığı ve geçerli bir paket fiyatı zorunludur." });

            var validItems = (dto.Items ?? new List<DailyMenuItemInputDto>())
                .Where(i => i.ProductId > 0 && i.Quantity > 0)
                .ToList();

            if (validItems.Count == 0)
                return BadRequest(new { message = "Pakete en az bir ürün ve pozitif adet eklemelisiniz." });

            var productIds = validItems.Select(i => i.ProductId).Distinct().ToList();
            var existingProductIds = await _context.Products
                .Where(p => productIds.Contains(p.Id))
                .Select(p => p.Id)
                .ToListAsync();

            if (existingProductIds.Count != productIds.Count)
                return BadRequest(new { message = "Seçilen ürünlerden biri veya birkaçı menüde bulunamadı." });

            var entity = new DailyMenuPackage
            {
                Title = dto.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
                PackagePrice = dto.PackagePrice,
                IsActive = dto.IsActive ?? true,
                CreatedAt = DateTime.Now,
                Items = validItems.Select(i => new DailyMenuPackageItem
                {
                    ProductId = i.ProductId,
                    Quantity = i.Quantity
                }).ToList()
            };

            _context.DailyMenuPackages.Add(entity);
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Günün menüsü paketi kaydedildi.", id = entity.Id });
        }

        // 15. GÜNÜN MENÜSÜ PAKETİNİ SİLME (Pasife Alma)
        [HttpDelete("daily-menu/{id}")]
        public async Task<IActionResult> DeleteDailyMenuPackage(int id)
        {
            var pkg = await _context.DailyMenuPackages.FirstOrDefaultAsync(p => p.Id == id);
            if (pkg == null)
                return NotFound(new { message = "Günün menüsü paketi bulunamadı." });

            pkg.IsActive = false;
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Günün menüsü paketi kaldırıldı." });
        }

        // 16. PERSONEL GÜNÜN MENÜSÜ SATIŞ RAPORU
        [HttpGet("daily-menu-sales")]
        public async Task<IActionResult> GetDailyMenuSales()
        {
            var sales = await (
                from oi in _context.OrderItems.AsNoTracking()
                join o in _context.Orders.AsNoTracking() on oi.OrderId equals o.Id
                where oi.DailyMenuPackageId != null && o.Status != "İptal Edildi"
                group new { oi, o } by o.WaiterName into g
                select new
                {
                    WaiterName = string.IsNullOrWhiteSpace(g.Key) ? "Personel" : g.Key!,
                    TotalPackagesSold = g.Sum(x => x.oi.Quantity),
                    TotalRevenue = g.Sum(x => x.oi.UnitPrice * x.oi.Quantity)
                })
                .OrderByDescending(x => x.TotalRevenue)
                .ToListAsync();

            return Ok(sales);
        }
    }

    // Yardımcı DTO Sınıfları
    public class TableDto
    {
        public string TableNumber { get; set; } = string.Empty;
    }

    public class UpdateUserDto
    {
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Password { get; set; }
        public int RoleId { get; set; }
    }

    public class CreateDailyMenuPackageDto
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal PackagePrice { get; set; }
        public bool? IsActive { get; set; } = true;
        public List<DailyMenuItemInputDto>? Items { get; set; }
    }

    public class DailyMenuItemInputDto
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; }
    }
}