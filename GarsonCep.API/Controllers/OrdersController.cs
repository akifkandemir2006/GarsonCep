using GarsonCep.API.Hubs;
using GarsonCep.API.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;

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

        // 1. Garson Sipariş Girer
        [HttpPost("create")]
        public async Task<IActionResult> CreateOrder([FromBody] CreateOrderDto model)
        {
            var table = await _context.Tables.FindAsync(model.TableId);
            if (table == null) return NotFound(new { message = "Masa bulunamadı." });

            var waiter = await _context.Users.FindAsync(model.WaiterId);
            string waiterName = waiter?.FullName ?? "Personel";

            var order = new Order
            {
                TableId = model.TableId,
                WaiterId = model.WaiterId,
                WaiterName = waiterName,
                TableNumber = table.TableNumber,
                Status = "Hazırlanıyor" // Türkçe standart durum
            };

            foreach (var item in model.Items)
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product != null)
                {
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity,
                        UnitPrice = product.Price,
                        Note = item.Note
                    });
                }
            }

            // Toplam tutarı hesapla ve ata
            order.TotalAmount = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);

            // Ürün açıklamalarını metin olarak birleştir (Mutfak / Teslimat kartları için)
            order.ItemsDescription = string.Join(", ", order.OrderItems.Select(i => $"{i.Quantity}x {i.Product?.Name ?? "Ürün"}"));

            _context.Orders.Add(order);
            table.Status = "Dolu";
            await _context.SaveChangesAsync();

            // SignalR ile canlı bildirim gönder
            await _hubContext.Clients.All.SendAsync("ReceiveOrder");

            return Ok(new { message = "Sipariş mutfağa iletildi.", orderId = order.Id });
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

            order.Status = "İptal Edildi";
            order.CancelReason = cancelReason;

            var table = await _context.Tables.FindAsync(order.TableId);

            // Eğer daha önceden masaya yansıtılmış tutar varsa düşelim
            if (order.Status == "Teslim Edildi" && table != null)
            {
                decimal orderTotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                table.CurrentTotal -= orderTotal;
                if (table.CurrentTotal < 0) table.CurrentTotal = 0;
            }

            // Masadaki aktif başka sipariş kalmadıysa masayı boşalt
            if (table != null)
            {
                var remainingOrders = await _context.Orders.AnyAsync(o => o.TableId == table.Id && o.Id != orderId && o.Status != "Kapatıldı" && o.Status != "İptal Edildi");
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