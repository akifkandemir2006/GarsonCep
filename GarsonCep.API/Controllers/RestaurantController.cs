using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RestaurantController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RestaurantController(AppDbContext context)
        {
            _context = context;
        }

        // 1. Tüm Masaları ve Durumlarını Getir (Garson Masa Planı için)
        [HttpGet("tables")]
        public async Task<IActionResult> GetTables()
        {
            var tables = await _context.Tables.ToListAsync();
            return Ok(tables);
        }

        // 2. Tüm Menü Ürünlerini Getir (Garson Sipariş Ekranı için)
        [HttpGet("products")]
        public async Task<IActionResult> GetProducts()
        {
            var products = await _context.Products.Where(p => p.IsAvailable).ToListAsync();
            return Ok(products);
        }

        // 3. Belirli Bir Masanın Güncel Adisyonunu ve Siparişlerini Getir
        [HttpGet("table-details/{tableId}")]
        public async Task<IActionResult> GetTableDetails(int tableId)
        {
            var table = await _context.Tables.FindAsync(tableId);
            if (table == null) return NotFound("Masa bulunamadı.");

            // O masaya ait tüm siparişleri, kalemleri ve ürün detaylarını çekiyoruz
            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Where(o => o.TableId == tableId)
                .OrderByDescending(o => o.Id)
                .ToListAsync();

            return Ok(new
            {
                tableNumber = table.TableNumber,
                status = table.Status,
                currentTotal = table.CurrentTotal,
                orders = orders.Select(o => new
                {
                    id = o.Id,
                    status = o.Status ?? "Pending",
                    createdAt = o.CreatedAt,
                    orderItems = o.OrderItems.Select(oi => new
                    {
                        id = oi.Id,
                        quantity = oi.Quantity,
                        unitPrice = oi.UnitPrice,
                        note = oi.Note ?? "",
                        product = oi.Product != null ? new { name = oi.Product.Name } : new { name = "Ürün" }
                    }).ToList()
                }).ToList()
            });
        }
    }
}