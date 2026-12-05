using GarsonCep.API.Data;
using GarsonCep.API.Hubs;
using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrdersController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IHubContext<OrderHub> _hubContext;

        public OrdersController(AppDbContext context, IHubContext<OrderHub> hubContext)
        {
            _context = context;
            _hubContext = hubContext;
        }

        public class CreateOrderDto
        {
            public int TableId { get; set; }
            public int WaiterId { get; set; }
            public List<OrderItemDto> Items { get; set; } = new();
        }

        public class OrderItemDto
        {
            public int ProductId { get; set; }
            public int Quantity { get; set; }
            public string? Note { get; set; }
        }

        // 1. Garson Sipariş Girer (Stok Kontrolü ve Otomatik Stok Düşümü Dahil)
        [HttpPost("create")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDto model)
        {
            if (model.Items == null || model.Items.Count == 0)
                return BadRequest(new { message = "Sipariş en az bir ürün içermelidir." });

            var table = await _context.Tables.FindAsync(model.TableId);
            if (table == null) return NotFound(new { message = "Masa bulunamadı." });

            var waiter = await _context.Users.FindAsync(model.WaiterId);
            string waiterName = waiter?.FullName ?? "Personel";

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var order = new Order
                {
                    TableId = model.TableId,
                    WaiterId = model.WaiterId,
                    WaiterName = waiterName,
                    TableNumber = table.TableNumber,
                    Status = "Hazırlanıyor"
                };

                // Aynı stok kaleminden birden fazla ürün düşerse toplam ihtiyacı biriktir
                var requiredStockByItemId = new Dictionary<int, decimal>();
                var descriptionParts = new List<string>();

                foreach (var item in model.Items)
                {
                    if (item.Quantity <= 0) continue;

                    var product = await _context.Products
                        .Include(p => p.StockItem)
                        .FirstOrDefaultAsync(p => p.Id == item.ProductId);

                    if (product != null)
                    {
                        order.OrderItems.Add(new OrderItem
                        {
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            UnitPrice = product.Price,
                            Note = item.Note
                        });

                        descriptionParts.Add($"{item.Quantity}x {product.Name}");

                        if (product.StockItemId.HasValue && product.StockConsumptionPerUnit > 0)
                        {
                            int stockItemId = product.StockItemId.Value;
                            decimal neededQty = item.Quantity * product.StockConsumptionPerUnit;

                            if (requiredStockByItemId.ContainsKey(stockItemId))
                                requiredStockByItemId[stockItemId] += neededQty;
                            else
                                requiredStockByItemId[stockItemId] = neededQty;
                        }
                    }
                }

                if (order.OrderItems.Count == 0)
                    return BadRequest(new { message = "Geçerli sipariş kalemi bulunamadı." });

                // Stok yeterliliği kontrolü ve düşümü
                foreach (var kvp in requiredStockByItemId)
                {
                    var stockItem = await _context.StockItems.FindAsync(kvp.Key);
                    if (stockItem == null) continue;

                    if (stockItem.CurrentQuantity < kvp.Value)
                    {
                        await transaction.RollbackAsync();
                        return BadRequest(new
                        {
                            message = $"Yetersiz stok: '{stockItem.Name}' için gereken {kvp.Value} {stockItem.Unit}, mevcut stok {stockItem.CurrentQuantity} {stockItem.Unit}."
                        });
                    }

                    stockItem.CurrentQuantity -= kvp.Value;
                    stockItem.UpdatedAt = DateTime.Now;

                    _context.StockMovements.Add(new StockMovement
                    {
                        StockItemId = stockItem.Id,
                        MovementType = "Sipariş Düşümü",
                        Quantity = kvp.Value,
                        RemainingQuantity = stockItem.CurrentQuantity,
                        Note = $"{table.TableNumber} siparişi ({string.Join(", ", descriptionParts)})",
                        CreatedAt = DateTime.Now
                    });
                }

                order.TotalAmount = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                order.ItemsDescription = string.Join(", ", descriptionParts);

                _context.Orders.Add(order);
                table.Status = "Dolu";

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _hubContext.Clients.All.SendAsync("ReceiveOrder");

                return Ok(new { message = "Sipariş mutfağa iletildi.", orderId = order.Id });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = "Sipariş oluşturulurken bir hata oluştu.", detail = ex.Message });
            }
        }

        // 2. Mutfak/Barista Siparişi Hazırlandı İşaretler
        [HttpPut("mark-as-ready/{orderId}")]
        public async Task<IActionResult> MarkAsReady(int orderId)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return NotFound(new { message = "Sipariş bulunamadı." });

            order.Status = "Hazır";
            await _context.SaveChangesAsync();

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");

            return Ok(new { message = "Sipariş hazır olarak işaretlendi." });
        }

        // 3. Garson Siparişi Masaya Teslim Etti
        [HttpPut("mark-as-delivered/{orderId}")]
        public async Task<IActionResult> MarkAsDelivered(int orderId)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return NotFound(new { message = "Sipariş bulunamadı." });

            order.Status = "Teslim Edildi";

            var table = await _context.Tables.FindAsync(order.TableId);
            if (table != null)
            {
                decimal orderTotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                table.CurrentTotal += orderTotal;
            }

            await _context.SaveChangesAsync();
            await _hubContext.Clients.All.SendAsync("ReceiveOrder");

            return Ok(new { message = "Sipariş masaya teslim edildi." });
        }

        // 4. Bir Masaya Ait Tüm Siparişleri Listeleme (Adisyon Detayı İçin)
        [HttpGet("table-orders/{tableId}")]
        public async Task<IActionResult> GetTableOrders(int tableId)
        {
            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .Where(o => o.TableId == tableId)
                .OrderByDescending(o => o.Id)
                .ToListAsync();

            return Ok(orders);
        }

        // 5. Komple Siparişi İptal Etme / Silme
        [HttpDelete("delete-order/{orderId}")]
        public async Task<IActionResult> DeleteCompleteOrder(int orderId, [FromQuery] string cancelReason = "Müşteri vazgeçti")
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return NotFound(new { message = "Sipariş bulunamadı." });
            }

            bool wasDelivered = string.Equals(order.Status, "Teslim Edildi", StringComparison.OrdinalIgnoreCase);

            order.Status = "İptal Edildi";
            order.CancelReason = cancelReason;

            var table = await _context.Tables.FindAsync(order.TableId);

            if (wasDelivered && table != null)
            {
                decimal orderTotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                table.CurrentTotal -= orderTotal;
                if (table.CurrentTotal < 0) table.CurrentTotal = 0;
            }

            if (table != null)
            {
                var remainingOrders = await _context.Orders.AnyAsync(o =>
                    o.TableId == table.Id &&
                    o.Id != orderId &&
                    o.Status != "Kapatıldı" &&
                    o.Status != "İptal Edildi");

                if (!remainingOrders)
                {
                    table.Status = "Boş";
                    table.CurrentTotal = 0;
                }
            }

            await _context.SaveChangesAsync();
            await _hubContext.Clients.All.SendAsync("ReceiveOrder");

            return Ok(new { message = $"Sipariş iptal edildi. Nedeni: {cancelReason}" });
        }
    }
}