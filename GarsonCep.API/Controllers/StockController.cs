using GarsonCep.API.Data;
using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StockController : ControllerBase
    {
        private readonly AppDbContext _context;

        public StockController(AppDbContext context)
        {
            _context = context;
        }

        public class CreateStockItemDto
        {
            public string Name { get; set; } = string.Empty;
            public string Unit { get; set; } = "Adet";
            public decimal CurrentQuantity { get; set; }
            public decimal CriticalLevel { get; set; }
            public decimal UnitCost { get; set; }
        }

        public class StockMovementDto
        {
            public int StockItemId { get; set; }
            public string MovementType { get; set; } = "Giriş"; // Giriş, Çıkış, Sayım
            public decimal Quantity { get; set; }
            public string? Note { get; set; }
        }

        public class LinkProductStockDto
        {
            public int ProductId { get; set; }
            public int? StockItemId { get; set; }
            public decimal StockConsumptionPerUnit { get; set; }
        }

        public class RecipeIngredientInputDto
        {
            public int StockItemId { get; set; }
            public decimal QuantityPerUnit { get; set; }
        }

        public class SaveProductRecipeDto
        {
            public int ProductId { get; set; }
            public List<RecipeIngredientInputDto> Ingredients { get; set; } = new();
        }

        // Tüm stok kalemleri + kritik stok durumu + bu stoğu kullanan ürünler
        [HttpGet("items")]
        public async Task<IActionResult> GetItems()
        {
            var recipes = await _context.ProductStockRecipes
                .AsNoTracking()
                .Include(r => r.Product)
                .ToListAsync();

            var items = await _context.StockItems
                .AsNoTracking()
                .OrderBy(s => s.Name)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Unit,
                    s.CurrentQuantity,
                    s.CriticalLevel,
                    s.UnitCost,
                    s.UpdatedAt,
                    IsCritical = s.CurrentQuantity <= s.CriticalLevel
                })
                .ToListAsync();

            var result = items.Select(s =>
            {
                var usedBy = recipes
                    .Where(r => r.StockItemId == s.Id && r.Product != null)
                    .Select(r => $"{r.Product!.Name} ({r.QuantityPerUnit} {s.Unit})")
                    .Distinct()
                    .ToList();

                return new
                {
                    s.Id,
                    s.Name,
                    s.Unit,
                    s.CurrentQuantity,
                    s.CriticalLevel,
                    s.UnitCost,
                    s.UpdatedAt,
                    s.IsCritical,
                    UsedByProducts = usedBy
                };
            });

            return Ok(result);
        }

        // Bir ürünün reçetesini getir
        [HttpGet("recipe/{productId}")]
        public async Task<IActionResult> GetProductRecipe(int productId)
        {
            var productExists = await _context.Products.AnyAsync(p => p.Id == productId);
            if (!productExists)
                return NotFound(new { message = "Ürün bulunamadı." });

            var ingredients = await _context.ProductStockRecipes
                .AsNoTracking()
                .Where(r => r.ProductId == productId)
                .Include(r => r.StockItem)
                .OrderBy(r => r.Id)
                .Select(r => new
                {
                    r.Id,
                    r.ProductId,
                    r.StockItemId,
                    StockItemName = r.StockItem != null ? r.StockItem.Name : "Kalem",
                    Unit = r.StockItem != null ? r.StockItem.Unit : "Adet",
                    r.QuantityPerUnit
                })
                .ToListAsync();

            return Ok(ingredients);
        }

        // Bir ürünün tüm reçete malzemelerini kaydet (çoklu malzeme)
        [HttpPost("recipe")]
        public async Task<IActionResult> SaveProductRecipe([FromBody] SaveProductRecipeDto dto)
        {
            var product = await _context.Products.FindAsync(dto.ProductId);
            if (product == null)
                return NotFound(new { message = "Ürün bulunamadı." });

            var cleanIngredients = (dto.Ingredients ?? new List<RecipeIngredientInputDto>())
                .Where(i => i.StockItemId > 0 && i.QuantityPerUnit > 0)
                .GroupBy(i => i.StockItemId)
                .Select(g => new RecipeIngredientInputDto
                {
                    StockItemId = g.Key,
                    QuantityPerUnit = g.Sum(x => x.QuantityPerUnit)
                })
                .ToList();

            var requestedStockIds = cleanIngredients.Select(i => i.StockItemId).ToList();
            var existingStockIds = await _context.StockItems
                .Where(s => requestedStockIds.Contains(s.Id))
                .Select(s => s.Id)
                .ToListAsync();

            if (existingStockIds.Count != requestedStockIds.Count)
                return BadRequest(new { message = "Seçilen stok kalemlerinden biri bulunamadı." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var oldRows = await _context.ProductStockRecipes
                    .Where(r => r.ProductId == dto.ProductId)
                    .ToListAsync();

                _context.ProductStockRecipes.RemoveRange(oldRows);

                foreach (var ing in cleanIngredients)
                {
                    _context.ProductStockRecipes.Add(new ProductStockRecipe
                    {
                        ProductId = dto.ProductId,
                        StockItemId = ing.StockItemId,
                        QuantityPerUnit = ing.QuantityPerUnit
                    });
                }

                // Geriye dönük uyumluluk için ilk kalemi Product alanlarına da yansıt
                var first = cleanIngredients.FirstOrDefault();
                product.StockItemId = first?.StockItemId;
                product.StockConsumptionPerUnit = first?.QuantityPerUnit ?? 0;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new { success = true, message = "Ürün reçetesi kaydedildi." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Reçete kaydedilirken hata oluştu.", detail = ex.Message });
            }
        }

        // Yeni stok kalemi ekle
        [HttpPost("items")]
        public async Task<IActionResult> CreateItem([FromBody] CreateStockItemDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { message = "Stok kalemi adı zorunludur." });

            if (dto.CurrentQuantity < 0 || dto.CriticalLevel < 0 || dto.UnitCost < 0)
                return BadRequest(new { message = "Miktar, kritik seviye ve maliyet negatif olamaz." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var item = new StockItem
                {
                    Name = dto.Name.Trim(),
                    Unit = string.IsNullOrWhiteSpace(dto.Unit) ? "Adet" : dto.Unit.Trim(),
                    CurrentQuantity = dto.CurrentQuantity,
                    CriticalLevel = dto.CriticalLevel,
                    UnitCost = dto.UnitCost,
                    UpdatedAt = DateTime.Now
                };

                _context.StockItems.Add(item);
                await _context.SaveChangesAsync();

                if (item.CurrentQuantity > 0)
                {
                    _context.StockMovements.Add(new StockMovement
                    {
                        StockItemId = item.Id,
                        MovementType = "Giriş",
                        Quantity = item.CurrentQuantity,
                        RemainingQuantity = item.CurrentQuantity,
                        Note = "İlk açılış stoku",
                        CreatedAt = DateTime.Now
                    });
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                return Ok(new { success = true, message = "Stok kalemi eklendi.", id = item.Id });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Stok kalemi eklenirken hata oluştu.", detail = ex.Message });
            }
        }

        // Stok hareketi (Giriş / Çıkış / Sayım)
        [HttpPost("movements")]
        public async Task<IActionResult> AddMovement([FromBody] StockMovementDto dto)
        {
            if (dto.Quantity <= 0 && !string.Equals(dto.MovementType, "Sayım", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "Hareket miktarı sıfırdan büyük olmalıdır." });

            if (string.Equals(dto.MovementType, "Sayım", StringComparison.OrdinalIgnoreCase) && dto.Quantity < 0)
                return BadRequest(new { message = "Sayım miktarı negatif olamaz." });

            var item = await _context.StockItems.FindAsync(dto.StockItemId);
            if (item == null)
                return NotFound(new { message = "Stok kalemi bulunamadı." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                string typeNormalized = (dto.MovementType ?? "Giriş").Trim();
                decimal movementQty = dto.Quantity;

                if (string.Equals(typeNormalized, "Giriş", StringComparison.OrdinalIgnoreCase))
                {
                    item.CurrentQuantity += dto.Quantity;
                }
                else if (string.Equals(typeNormalized, "Çıkış", StringComparison.OrdinalIgnoreCase))
                {
                    if (item.CurrentQuantity < dto.Quantity)
                    {
                        await transaction.RollbackAsync();
                        return BadRequest(new { message = "Çıkış miktarı mevcut stoktan fazla olamaz." });
                    }
                    item.CurrentQuantity -= dto.Quantity;
                }
                else if (string.Equals(typeNormalized, "Sayım", StringComparison.OrdinalIgnoreCase))
                {
                    movementQty = Math.Abs(dto.Quantity - item.CurrentQuantity);
                    item.CurrentQuantity = dto.Quantity;
                }
                else
                {
                    await transaction.RollbackAsync();
                    return BadRequest(new { message = "Geçersiz hareket türü. (Giriş, Çıkış veya Sayım kullanın)" });
                }

                item.UpdatedAt = DateTime.Now;

                _context.StockMovements.Add(new StockMovement
                {
                    StockItemId = item.Id,
                    MovementType = typeNormalized,
                    Quantity = movementQty,
                    RemainingQuantity = item.CurrentQuantity,
                    Note = string.IsNullOrWhiteSpace(dto.Note) ? $"{typeNormalized} işlemi" : dto.Note.Trim(),
                    CreatedAt = DateTime.Now
                });

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new
                {
                    success = true,
                    message = "Stok hareketi kaydedildi.",
                    currentQuantity = item.CurrentQuantity
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Stok hareketi işlenirken hata oluştu.", detail = ex.Message });
            }
        }

        // Son stok hareketleri
        [HttpGet("movements")]
        public async Task<IActionResult> GetMovements([FromQuery] int take = 50)
        {
            int limit = Math.Clamp(take, 1, 200);

            var movements = await _context.StockMovements
                .AsNoTracking()
                .Include(m => m.StockItem)
                .OrderByDescending(m => m.CreatedAt)
                .Take(limit)
                .Select(m => new
                {
                    m.Id,
                    m.StockItemId,
                    StockItemName = m.StockItem != null ? m.StockItem.Name : "Kalem",
                    Unit = m.StockItem != null ? m.StockItem.Unit : "Adet",
                    m.MovementType,
                    m.Quantity,
                    m.RemainingQuantity,
                    m.Note,
                    m.CreatedAt
                })
                .ToListAsync();

            return Ok(movements);
        }

        // Menü ürününü stok kalemiyle eşleştir (tekli uyumluluk)
        [HttpPost("link-product")]
        public async Task<IActionResult> LinkProductToStock([FromBody] LinkProductStockDto dto)
        {
            var product = await _context.Products.FindAsync(dto.ProductId);
            if (product == null)
                return NotFound(new { message = "Ürün bulunamadı." });

            if (dto.StockItemId.HasValue)
            {
                var stockExists = await _context.StockItems.AnyAsync(s => s.Id == dto.StockItemId.Value);
                if (!stockExists)
                    return NotFound(new { message = "Seçilen stok kalemi bulunamadı." });
            }

            if (dto.StockConsumptionPerUnit < 0)
                return BadRequest(new { message = "Birim tüketim miktarı negatif olamaz." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var existingRecipes = await _context.ProductStockRecipes
                    .Where(r => r.ProductId == dto.ProductId)
                    .ToListAsync();
                _context.ProductStockRecipes.RemoveRange(existingRecipes);

                if (dto.StockItemId.HasValue && dto.StockConsumptionPerUnit > 0)
                {
                    _context.ProductStockRecipes.Add(new ProductStockRecipe
                    {
                        ProductId = dto.ProductId,
                        StockItemId = dto.StockItemId.Value,
                        QuantityPerUnit = dto.StockConsumptionPerUnit
                    });
                }

                product.StockItemId = dto.StockItemId;
                product.StockConsumptionPerUnit = dto.StockItemId.HasValue ? dto.StockConsumptionPerUnit : 0;

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new { success = true, message = "Ürün stok eşleştirmesi güncellendi." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Eşleştirme güncellenirken hata oluştu.", detail = ex.Message });
            }
        }

        // Stok kalemini sil
        [HttpDelete("items/{id}")]
        public async Task<IActionResult> DeleteItem(int id)
        {
            var item = await _context.StockItems.FindAsync(id);
            if (item == null)
                return NotFound(new { message = "Stok kalemi bulunamadı." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var recipeRows = await _context.ProductStockRecipes
                    .Where(r => r.StockItemId == id)
                    .ToListAsync();
                _context.ProductStockRecipes.RemoveRange(recipeRows);

                var linkedProducts = await _context.Products
                    .Where(p => p.StockItemId == id)
                    .ToListAsync();

                foreach (var product in linkedProducts)
                {
                    product.StockItemId = null;
                    product.StockConsumptionPerUnit = 0;
                }

                _context.StockItems.Remove(item);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new { success = true, message = "Stok kalemi silindi." });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Stok kalemi silinirken hata oluştu.", detail = ex.Message });
            }
        }
    }
}