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

        // Dto Yapıları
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
            if (table == null) return NotFound("Masa bulunamadı.");

            var order = new Order
            {
                TableId = model.TableId,
                WaiterId = model.WaiterId,
                Status = "Pending"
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

            _context.Orders.Add(order);
            table.Status = "Dolu";
            await _context.SaveChangesAsync();

            await _hubContext.Clients.Group("Barista").SendAsync("NewOrderReceived", order.Id);

            return Ok(new { message = "Sipariş mutfağa/bara iletildi.", orderId = order.Id });
        } // <--- CreateOrder Bitişi

        // 2. Barista Siparişi Hazırladı
        [HttpPut("mark-as-ready/{orderId}")]
        public async Task<IActionResult> MarkAsReady(int orderId)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return NotFound("Sipariş bulunamadı.");

            order.Status = "Ready";
            await _context.SaveChangesAsync();

            await _hubContext.Clients.Group("Waiters").SendAsync("OrderReadyForDelivery", order.Id);

            return Ok(new { message = "Sipariş hazır olarak işaretlendi, garsona bildirim gitti." });
        } // <--- MarkAsReady Bitişi

        // 3. Garson Siparişi Masaya Teslim Etti
        [HttpPut("mark-as-delivered/{orderId}")]
        public async Task<IActionResult> MarkAsDelivered(int orderId)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return NotFound("Sipariş bulunamadı.");

            order.Status = "Delivered";

            var table = await _context.Tables.FindAsync(order.TableId);
            if (table != null)
            {
                decimal orderTotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                table.CurrentTotal += orderTotal;
            }

            await _context.SaveChangesAsync();

            return Ok(new { message = "Sipariş masaya teslim edildi ve masanın adisyonuna eklendi." });
        } // <--- MarkAsDelivered Bitişi (İşte buradaki süslü parantez eksikti/yanlış yerdeydi)

        // 4. Sipariş Kalemi (Ürün) Silme / İptal Etme
        [HttpDelete("items/delete/{orderItemId}")]
        public async Task<IActionResult> DeleteOrderItem(int orderItemId)
        {
            var orderItem = await _context.OrderItems
                .Include(oi => oi.Order)
                .FirstOrDefaultAsync(oi => oi.Id == orderItemId);

            if (orderItem == null)
            {
                return NotFound(new { message = "Silinmek istenen ürün bulunamadı." });
            }

            var order = orderItem.Order;

            if (order.Status == "Delivered")
            {
                var table = await _context.Tables.FindAsync(order.TableId);
                if (table != null)
                {
                    table.CurrentTotal -= (orderItem.UnitPrice * orderItem.Quantity);
                    if (table.CurrentTotal < 0) table.CurrentTotal = 0;
                }
            }

            _context.OrderItems.Remove(orderItem);
            await _context.SaveChangesAsync();

            var remainingItemsCount = await _context.OrderItems.CountAsync(oi => oi.OrderId == order.Id);
            if (remainingItemsCount == 0)
            {
                var table = await _context.Tables.FindAsync(order.TableId);
                _context.Orders.Remove(order);

                var activeOrdersOnTable = await _context.Orders.CountAsync(o => o.TableId == order.TableId && o.Id != order.Id);
                if (activeOrdersOnTable == 0 && table != null)
                {
                    table.Status = "Boş";
                    table.CurrentTotal = 0;
                }

                await _context.SaveChangesAsync();
            }

            await _hubContext.Clients.All.SendAsync("OrderUpdated");

            return Ok(new { message = "Ürün siparişten başarıyla silindi." });
        } // <--- DeleteOrderItem Bitişi
        // 5. Bir Masaya Ait Tüm Geçmiş/Aktif Siparişleri Listeleme (Adisyon Detayı İçin)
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

        // 6. Komple Siparişi Silme / İptal Etme (Tüm Adisyonu veya Hazırlanan Siparişi Kaldırma)
        [HttpDelete("delete-order/{orderId}")]
        public async Task<IActionResult> DeleteCompleteOrder(int orderId)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return NotFound(new { message = "Sipariş bulunamadı." });
            }

            var table = await _context.Tables.FindAsync(order.TableId);

            // Eğer sipariş daha önce teslim edildiyse (adisyona yansıdıysa), tutarını masanın toplamından düşelim
            if (order.Status == "Delivered" && table != null)
            {
                decimal orderTotal = order.OrderItems.Sum(i => i.UnitPrice * i.Quantity);
                table.CurrentTotal -= orderTotal;
                if (table.CurrentTotal < 0) table.CurrentTotal = 0;
            }

            // Siparişe ait kalemleri ve siparişi sil
            _context.OrderItems.RemoveRange(order.OrderItems);
            _context.Orders.Remove(order);

            // Masada başka aktif sipariş kalmadıysa masayı boş yap
            if (table != null)
            {
                var remainingOrders = await _context.Orders.AnyAsync(o => o.TableId == table.Id && o.Id != orderId);
                if (!remainingOrders)
                {
                    table.Status = "Boş";
                    table.CurrentTotal = 0;
                }
            }

            await _context.SaveChangesAsync();
            await _hubContext.Clients.All.SendAsync("OrderUpdated");

            return Ok(new { message = "Sipariş tamamen iptal edildi / silindi." });
        }
    } // <--- OrdersController Sınıf Bitişi
} // <--- Namespace Bitişi