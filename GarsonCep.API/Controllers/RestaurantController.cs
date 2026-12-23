using System.Collections;
using GarsonCep.API.Data;
using GarsonCep.API.Hubs;
using GarsonCep.API.Models;
using GarsonCep.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RestaurantController : ControllerBase
    {
        private readonly IRestaurantService _restaurantService;
        private readonly IHubContext<OrderHub> _hubContext;
        private readonly AppDbContext _context;

        public RestaurantController(
            IRestaurantService restaurantService,
            IHubContext<OrderHub> hubContext,
            AppDbContext context)
        {
            _restaurantService = restaurantService;
            _hubContext = hubContext;
            _context = context;
        }

        [HttpGet("tables")]
        public async Task<IActionResult> GetTables()
        {
            var tables = await _restaurantService.GetAllTablesAsync();
            return Ok(tables);
        }

        // --- Yeni Masa Ekleme Endpoint'i (İsim çakışma kontrolü ile) ---
        [HttpPost("create-table")]
        public async Task<IActionResult> CreateTable([FromBody] TableCreateDto dto)
        {
            var result = await _restaurantService.CreateTableAsync(dto);
            if (!result.Success) return BadRequest(new { message = result.Message });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = result.Message });
        }

        [HttpGet("products")]
        public async Task<IActionResult> GetProducts()
        {
            var products = await _restaurantService.GetAvailableProductsAsync();
            return Ok(products);
        }

        [HttpGet("categories")]
        public async Task<IActionResult> GetCategories()
        {
            var categories = await _restaurantService.GetAllCategoriesAsync();
            return Ok(categories);
        }

        [HttpGet("menu")]
        public async Task<IActionResult> GetMenu()
        {
            var menu = await _restaurantService.GetFullMenuAsync();
            return Ok(menu);
        }

        // --- Ürün Güncelleme Endpoint'i (Admin Paneli İçin) ---
        [HttpPut("update-product/{id}")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] ProductUpdateDto dto)
        {
            var success = await _restaurantService.UpdateProductAsync(id, dto);
            if (!success) return NotFound(new { message = "Ürün bulunamadı." });

            return Ok(new { success = true, message = "Ürün başarıyla güncellendi." });
        }

        [HttpGet("table-details/{tableId}")]
        public async Task<IActionResult> GetTableDetails(int tableId)
        {
            var details = await _restaurantService.GetTableDetailsAsync(tableId);
            if (details == null) return NotFound(new { message = "Masa bulunamadı." });
            return Ok(details);
        }

        [HttpPost("close-table/{tableId}")]
        public async Task<IActionResult> CloseTable(int tableId)
        {
            var success = await _restaurantService.CloseTableAsync(tableId);
            if (!success) return NotFound(new { message = "Masa bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true });
        }

        [HttpPost("update-table/{tableId}")]
        public async Task<IActionResult> UpdateTable(int tableId, [FromBody] TableUpdateDto updateDto)
        {
            var success = await _restaurantService.UpdateTableAsync(tableId, updateDto);
            if (!success) return NotFound(new { message = "Masa bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true });
        }

        [HttpGet("kitchen-orders")]
        public async Task<IActionResult> GetKitchenOrders()
        {
            var orders = await _restaurantService.GetKitchenOrdersAsync();
            return Ok(orders);
        }

        [HttpPost("create-order")]
        public async Task<IActionResult> CreateOrder([FromBody] OrderCreateDto dto)
        {
            var success = await _restaurantService.CreateOrderAsync(dto);
            if (!success) return BadRequest(new { message = "Sipariş oluşturulamadı." });

            await DeductStockForOrderAsync(dto);

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true });
        }

        private async Task DeductStockForOrderAsync(OrderCreateDto dto)
        {
            if (dto == null) return;

            var lines = ExtractOrderLines(dto);
            if (lines.Count == 0) return;

            string tableLabel = GetStringProperty(dto, "TableNumber")
                ?? GetStringProperty(dto, "TableName")
                ?? "Masa";

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                foreach (var line in lines)
                {
                    if (line.Quantity <= 0) continue;

                    Product? product = null;
                    if (line.ProductId > 0)
                    {
                        product = await _context.Products.FirstOrDefaultAsync(p => p.Id == line.ProductId);
                    }
                    else if (!string.IsNullOrWhiteSpace(line.ProductName))
                    {
                        string targetName = line.ProductName.Trim();
                        product = await _context.Products.FirstOrDefaultAsync(p => p.Name == targetName);
                    }

                    if (product == null)
                        continue;

                    var recipes = await _context.ProductStockRecipes
                        .Where(r => r.ProductId == product.Id && r.QuantityPerUnit > 0)
                        .ToListAsync();

                    var deductions = new List<(int StockItemId, decimal PerUnit)>();

                    if (recipes.Count > 0)
                    {
                        deductions.AddRange(recipes.Select(r => (r.StockItemId, r.QuantityPerUnit)));
                    }
                    else if (product.StockItemId.HasValue && product.StockConsumptionPerUnit > 0)
                    {
                        deductions.Add((product.StockItemId.Value, product.StockConsumptionPerUnit));
                    }

                    foreach (var (stockItemId, perUnit) in deductions)
                    {
                        var stockItem = await _context.StockItems.FirstOrDefaultAsync(s => s.Id == stockItemId);
                        if (stockItem == null)
                            continue;

                        decimal totalDeduction = perUnit * line.Quantity;

                        stockItem.CurrentQuantity -= totalDeduction;
                        if (stockItem.CurrentQuantity < 0)
                            stockItem.CurrentQuantity = 0;

                        stockItem.UpdatedAt = DateTime.Now;

                        _context.StockMovements.Add(new StockMovement
                        {
                            StockItemId = stockItem.Id,
                            MovementType = "Sipariş Düşümü",
                            Quantity = totalDeduction,
                            RemainingQuantity = stockItem.CurrentQuantity,
                            Note = $"{tableLabel} - {product.Name} ({line.Quantity} adet)",
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
            }
        }

        private static List<(int ProductId, string? ProductName, decimal Quantity)> ExtractOrderLines(object dto)
        {
            var result = new List<(int ProductId, string? ProductName, decimal Quantity)>();
            var type = dto.GetType();

            var collectionProp = type.GetProperty("Items")
                ?? type.GetProperty("OrderItems")
                ?? type.GetProperty("Products");

            if (collectionProp?.GetValue(dto) is not IEnumerable rawItems)
                return result;

            foreach (var item in rawItems)
            {
                if (item == null) continue;

                int productId = GetIntProperty(item, "ProductId")
                    ?? GetIntProperty(item, "Id")
                    ?? 0;

                string? productName = GetStringProperty(item, "ProductName")
                    ?? GetStringProperty(item, "Name");

                decimal quantity = GetDecimalProperty(item, "Quantity")
                    ?? GetDecimalProperty(item, "Count")
                    ?? GetDecimalProperty(item, "Amount")
                    ?? 0m;

                if (quantity > 0)
                {
                    result.Add((productId, productName, quantity));
                }
            }

            return result;
        }

        private static int? GetIntProperty(object obj, string propName)
        {
            var val = obj.GetType().GetProperty(propName)?.GetValue(obj);
            if (val == null) return null;
            return int.TryParse(val.ToString(), out int parsed) ? parsed : null;
        }

        private static decimal? GetDecimalProperty(object obj, string propName)
        {
            var val = obj.GetType().GetProperty(propName)?.GetValue(obj);
            if (val == null) return null;
            return decimal.TryParse(val.ToString(), out decimal parsed) ? parsed : null;
        }

        private static string? GetStringProperty(object obj, string propName)
        {
            return obj.GetType().GetProperty(propName)?.GetValue(obj)?.ToString();
        }

        private static void UpdateTableTotalIfExists(Table table, decimal addedAmount)
        {
            var totalProp = typeof(Table).GetProperty("CurrentTotal")
                ?? typeof(Table).GetProperty("TotalAmount")
                ?? typeof(Table).GetProperty("CurrentAmount");

            if (totalProp != null && totalProp.CanRead && totalProp.CanWrite)
            {
                var currentVal = totalProp.GetValue(table);
                decimal currentDecimal = 0m;
                if (currentVal != null && decimal.TryParse(currentVal.ToString(), out decimal parsed))
                {
                    currentDecimal = parsed;
                }

                totalProp.SetValue(table, currentDecimal + addedAmount);
            }
        }

        private static void SetTableTotalIfExists(Table table, decimal newTotal)
        {
            var totalProp = typeof(Table).GetProperty("CurrentTotal")
                ?? typeof(Table).GetProperty("TotalAmount")
                ?? typeof(Table).GetProperty("CurrentAmount");

            if (totalProp != null && totalProp.CanWrite)
            {
                totalProp.SetValue(table, newTotal);
            }
        }

        [HttpPost("update-order-status/{orderId}")]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, [FromBody] StatusUpdateDto dto)
        {
            var success = await _restaurantService.UpdateOrderStatusAsync(orderId, dto.Status);
            if (!success) return NotFound(new { message = "Sipariş bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");

            if (string.Equals(dto.Status?.Trim(), "Hazır", StringComparison.OrdinalIgnoreCase))
            {
                var orderInfo = await _context.Orders
                    .AsNoTracking()
                    .Where(o => o.Id == orderId)
                    .Select(o => new
                    {
                        o.TableId,
                        o.TableNumber,
                        o.ItemsDescription,
                        o.WaiterName
                    })
                    .FirstOrDefaultAsync();

                await _hubContext.Clients.All.SendAsync("ReceiveDeliveryNotification", new
                {
                    orderId = orderId,
                    tableId = orderInfo?.TableId ?? 0,
                    tableNumber = orderInfo?.TableNumber ?? "Masa",
                    itemsDescription = orderInfo?.ItemsDescription ?? "Sipariş hazır",
                    waiterName = orderInfo?.WaiterName ?? "Personel",
                    createdAt = DateTime.Now.ToString("HH:mm")
                });
            }

            return Ok(new { success = true });
        }

        [HttpPost("move-table")]
        public async Task<IActionResult> MoveTable([FromBody] TableTransferDto dto)
        {
            var result = await _restaurantService.MoveTableAsync(dto.SourceTableId, dto.TargetTableId);
            if (!result.Success) return BadRequest(new { message = result.Message });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = result.Message });
        }

        [HttpPost("merge-tables")]
        public async Task<IActionResult> MergeTables([FromBody] TableTransferDto dto)
        {
            var result = await _restaurantService.MergeTablesAsync(dto.SourceTableId, dto.TargetTableId);
            if (!result.Success) return BadRequest(new { message = result.Message });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = result.Message });
        }

        [HttpPost("cancel-order/{orderId}")]
        public async Task<IActionResult> CancelOrder(int orderId, [FromBody] CancelReasonDto dto)
        {
            var success = await _restaurantService.CancelOrderAsync(orderId, dto.Reason);
            if (!success) return NotFound(new { message = "Sipariş bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true });
        }

        [HttpPost("delete-order/{id}")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            var success = await _restaurantService.DeleteOrderAsync(id);
            if (!success) return NotFound(new { message = "Sipariş bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { message = "Sipariş başarıyla kaldırıldı." });
        }

        // --- Sipariş Bazlı ve Parçalı Ödeme Endpoint'leri ---
        [HttpPost("pay-selected-orders")]
        public async Task<IActionResult> PaySelectedOrders([FromBody] PayOrdersDto dto)
        {
            var result = await _restaurantService.PaySelectedOrdersAsync(dto);
            if (!result.Success) return BadRequest(new { message = result.Message });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, remainingAmount = result.RemainingAmount, message = result.Message });
        }

        [HttpPost("partial-payment")]
        public async Task<IActionResult> PartialPayment([FromBody] PartialPaymentRequestDto dto)
        {
            if (dto == null || dto.TableId <= 0)
                return BadRequest(new { message = "Geçerli bir masa seçilmelidir." });

            if (dto.PaidAmount <= 0)
                return BadRequest(new { message = "Geçerli bir ödeme tutarı giriniz." });

            var table = await _context.Tables.FirstOrDefaultAsync(t => t.Id == dto.TableId);
            if (table == null)
                return NotFound(new { message = "Masa bulunamadı." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var openOrders = await _context.Orders
                    .Where(o =>
                        o.TableId == dto.TableId &&
                        o.Status != "Kapatıldı" &&
                        o.Status != "İptal Edildi" &&
                        o.Status != "Paid" &&
                        o.Status != "Ödendi" &&
                        o.Status != "Cancelled" &&
                        o.Status != "İptal")
                    .OrderBy(o => o.Id)
                    .ToListAsync();

                if (openOrders.Count == 0)
                    return BadRequest(new { message = "Ödenecek geçerli sipariş bulunamadı." });

                decimal currentTotal = openOrders.Sum(o => o.TotalAmount);
                if (currentTotal <= 0)
                    return BadRequest(new { message = "Masada ödenecek bakiye bulunamadı." });

                decimal paymentToApply = dto.PaidAmount;
                decimal remainingTotal = Math.Max(0m, currentTotal - paymentToApply);
                decimal amountLeftToDeduct = paymentToApply;

                foreach (var order in openOrders)
                {
                    if (amountLeftToDeduct <= 0m)
                        break;

                    if (order.TotalAmount <= amountLeftToDeduct)
                    {
                        amountLeftToDeduct -= order.TotalAmount;
                        order.TotalAmount = 0m;
                        if (remainingTotal <= 0.01m)
                            order.Status = "Ödendi";
                    }
                    else
                    {
                        order.TotalAmount -= amountLeftToDeduct;
                        amountLeftToDeduct = 0m;
                    }
                }

                bool isFullyPaid = remainingTotal <= 0.01m;

                if (isFullyPaid)
                {
                    foreach (var order in openOrders)
                    {
                        order.TotalAmount = 0m;
                        order.Status = "Kapatıldı";
                    }

                    table.Status = "Boş";
                    SetTableTotalIfExists(table, 0m);
                }
                else
                {
                    table.Status = "Dolu";
                    SetTableTotalIfExists(table, remainingTotal);
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _hubContext.Clients.All.SendAsync("ReceiveOrder");

                return Ok(new
                {
                    success = true,
                    paidAmount = paymentToApply,
                    paymentType = string.IsNullOrWhiteSpace(dto.PaymentType) ? "Nakit" : dto.PaymentType.Trim(),
                    remainingAmount = remainingTotal,
                    tableClosed = isFullyPaid,
                    message = isFullyPaid
                        ? "Hesap tamamen tahsil edildi ve masa kapatıldı."
                        : $"{paymentToApply:0.##} TL tahsil edildi. Kalan tutar: {remainingTotal:0.##} TL."
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { success = false, message = "Parçalı ödeme sırasında hata oluştu.", detail = ex.Message });
            }
        }
        // ---------------------------------------------------

        // --- Rezervasyon Endpoint'leri ---
        [HttpPost("reservations")]
        public async Task<IActionResult> CreateReservation([FromBody] ReservationCreateDto dto)
        {
            var result = await _restaurantService.CreateReservationAsync(dto);
            if (!result.Success) return BadRequest(new { success = false, message = result.Message });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = result.Message });
        }

        [HttpGet("reservations/table/{tableId}")]
        public async Task<IActionResult> GetTableReservations(int tableId)
        {
            var reservations = await _restaurantService.GetTableReservationsAsync(tableId);
            return Ok(reservations);
        }

        [HttpPatch("reservations/{reservationId}/status")]
        public async Task<IActionResult> UpdateReservationStatus(int reservationId, [FromBody] ReservationStatusUpdateDto dto)
        {
            var updated = await _restaurantService.UpdateReservationStatusAsync(reservationId, dto.Status);
            if (!updated) return NotFound(new { success = false, message = "Rezervasyon bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = "Rezervasyon durumu güncellendi." });
        }

        [HttpDelete("reservations/{reservationId}")]
        public async Task<IActionResult> DeleteReservation(int reservationId)
        {
            var deleted = await _restaurantService.DeleteReservationAsync(reservationId);
            if (!deleted) return NotFound(new { success = false, message = "Rezervasyon bulunamadı." });

            await _hubContext.Clients.All.SendAsync("ReceiveOrder");
            return Ok(new { success = true, message = "Rezervasyon silindi." });
        }
        // --------------------------------

        // --- Personel -> Admin Mesaj Endpoint'leri ---
        [HttpPost("staff-messages")]
        public async Task<IActionResult> CreateStaffMessage([FromBody] StaffMessageCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Message))
                return BadRequest(new { success = false, message = "Mesaj boş olamaz." });

            var entity = new StaffMessage
            {
                SenderName = string.IsNullOrWhiteSpace(dto.SenderName) ? "Personel" : dto.SenderName.Trim(),
                Message = dto.Message.Trim(),
                CreatedAt = DateTime.Now,
                IsRead = false
            };

            _context.StaffMessages.Add(entity);
            await _context.SaveChangesAsync();

            await _hubContext.Clients.All.SendAsync("ReceiveStaffMessage", new
            {
                id = entity.Id,
                senderName = entity.SenderName,
                message = entity.Message,
                createdAt = entity.CreatedAt.ToString("dd.MM.yyyy HH:mm"),
                isRead = entity.IsRead
            });

            return Ok(new { success = true, message = "Mesajınız admin paneline iletildi.", id = entity.Id });
        }

        [HttpGet("staff-messages")]
        public async Task<IActionResult> GetStaffMessages()
        {
            var messages = await _context.StaffMessages
                .AsNoTracking()
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => new
                {
                    m.Id,
                    m.SenderName,
                    m.Message,
                    m.CreatedAt,
                    m.IsRead
                })
                .ToListAsync();

            return Ok(messages);
        }

        [HttpPatch("staff-messages/{id}/read")]
        [HttpPost("staff-messages/{id}/read")]
        public async Task<IActionResult> MarkStaffMessageAsRead(int id)
        {
            var entity = await _context.StaffMessages.FirstOrDefaultAsync(m => m.Id == id);
            if (entity == null) return NotFound(new { success = false, message = "Mesaj bulunamadı." });

            entity.IsRead = true;
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Mesaj okundu olarak işaretlendi." });
        }

        [HttpDelete("staff-messages/{id}")]
        public async Task<IActionResult> DeleteStaffMessage(int id)
        {
            var entity = await _context.StaffMessages.FirstOrDefaultAsync(m => m.Id == id);
            if (entity == null) return NotFound(new { success = false, message = "Mesaj bulunamadı." });

            _context.StaffMessages.Remove(entity);
            await _context.SaveChangesAsync();

            return Ok(new { success = true, message = "Mesaj silindi." });
        }

        [HttpGet("daily-menu")]
        public async Task<IActionResult> GetDailyMenuPackages()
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

        [HttpPost("orders/add-daily-menu")]
        public async Task<IActionResult> AddDailyMenuToOrder([FromBody] AddDailyMenuOrderDto dto)
        {
            if (dto == null || dto.TableId <= 0 || dto.DailyMenuPackageId <= 0)
                return BadRequest(new { success = false, message = "Masa ve günün menüsü seçimi zorunludur." });

            int packageQty = dto.Quantity <= 0 ? 1 : dto.Quantity;

            var pkg = await _context.DailyMenuPackages
                .Include(p => p.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(p => p.Id == dto.DailyMenuPackageId && p.IsActive);

            if (pkg == null)
                return NotFound(new { success = false, message = "Aktif günün menüsü paketi bulunamadı." });

            var table = await _context.Tables.FirstOrDefaultAsync(t => t.Id == dto.TableId);
            if (table == null)
                return NotFound(new { success = false, message = "Masa bulunamadı." });

            await using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var activeOrder = await _context.Orders
                    .FirstOrDefaultAsync(o =>
                        o.TableId == table.Id &&
                        o.Status != "Kapatıldı" &&
                        o.Status != "İptal Edildi" &&
                        o.Status != "Paid" &&
                        o.Status != "Ödendi" &&
                        o.Status != "Cancelled" &&
                        o.Status != "İptal");

                string waiterName = !string.IsNullOrWhiteSpace(dto.WaiterName)
                    ? dto.WaiterName.Trim()
                    : (activeOrder?.WaiterName ?? "Personel");

                if (activeOrder == null)
                {
                    activeOrder = new Order
                    {
                        TableId = table.Id,
                        TableNumber = table.TableNumber,
                        WaiterName = waiterName,
                        Status = "Hazırlanıyor",
                        CreatedAt = DateTime.Now,
                        TotalAmount = 0m,
                        ItemsDescription = string.Empty
                    };
                    _context.Orders.Add(activeOrder);
                    await _context.SaveChangesAsync();
                }

                var firstProductId = pkg.Items.FirstOrDefault()?.ProductId ?? 0;
                string packageItemLabel = $"{pkg.Title} (Günün Menüsü)";

                var orderItem = new OrderItem
                {
                    OrderId = activeOrder.Id,
                    ProductId = firstProductId,
                    Quantity = packageQty,
                    UnitPrice = pkg.PackagePrice,
                    DailyMenuPackageId = pkg.Id,
                    DailyMenuPackageTitle = pkg.Title
                };

                var itemNameProp = typeof(OrderItem).GetProperty("ProductName")
                    ?? typeof(OrderItem).GetProperty("Name")
                    ?? typeof(OrderItem).GetProperty("ItemName");
                if (itemNameProp != null && itemNameProp.CanWrite)
                {
                    itemNameProp.SetValue(orderItem, packageItemLabel);
                }

                _context.OrderItems.Add(orderItem);

                // Paket içindeki ürünlerin reçetelerine göre stok düşümü yap
                foreach (var pkgItem in pkg.Items)
                {
                    int totalProductCount = pkgItem.Quantity * packageQty;
                    if (totalProductCount <= 0) continue;

                    var product = pkgItem.Product ?? await _context.Products.FirstOrDefaultAsync(p => p.Id == pkgItem.ProductId);
                    if (product == null) continue;

                    var recipes = await _context.ProductStockRecipes
                        .Where(r => r.ProductId == product.Id && r.QuantityPerUnit > 0)
                        .ToListAsync();

                    var deductions = new List<(int StockItemId, decimal PerUnit)>();

                    if (recipes.Count > 0)
                    {
                        deductions.AddRange(recipes.Select(r => (r.StockItemId, r.QuantityPerUnit)));
                    }
                    else if (product.StockItemId.HasValue && product.StockConsumptionPerUnit > 0)
                    {
                        deductions.Add((product.StockItemId.Value, product.StockConsumptionPerUnit));
                    }

                    foreach (var (stockItemId, perUnit) in deductions)
                    {
                        var stockItem = await _context.StockItems.FirstOrDefaultAsync(s => s.Id == stockItemId);
                        if (stockItem == null) continue;

                        decimal totalDeduction = perUnit * totalProductCount;

                        stockItem.CurrentQuantity -= totalDeduction;
                        if (stockItem.CurrentQuantity < 0)
                            stockItem.CurrentQuantity = 0;

                        stockItem.UpdatedAt = DateTime.Now;

                        _context.StockMovements.Add(new StockMovement
                        {
                            StockItemId = stockItem.Id,
                            MovementType = "Sipariş Düşümü",
                            Quantity = totalDeduction,
                            RemainingQuantity = stockItem.CurrentQuantity,
                            Note = $"{table.TableNumber} - {pkg.Title} ({packageQty} paket -> {totalProductCount} {product.Name})",
                            CreatedAt = DateTime.Now
                        });
                    }
                }

                await _context.SaveChangesAsync();

                var allOrderItems = await _context.OrderItems
                    .Where(oi => oi.OrderId == activeOrder.Id)
                    .ToListAsync();

                activeOrder.TotalAmount = allOrderItems.Sum(oi => oi.UnitPrice * oi.Quantity);
                activeOrder.ItemsDescription = string.Join(", ",
                    allOrderItems.Select(oi =>
                    {
                        var label = itemNameProp?.GetValue(oi)?.ToString()
                            ?? oi.DailyMenuPackageTitle
                            ?? $"Ürün #{oi.ProductId}";
                        return $"{label} x{oi.Quantity}";
                    }));

                decimal addedPackageAmount = pkg.PackagePrice * packageQty;
                table.Status = "Dolu";
                UpdateTableTotalIfExists(table, addedPackageAmount);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                await _hubContext.Clients.All.SendAsync("ReceiveOrder");

                return Ok(new
                {
                    success = true,
                    message = $"{pkg.Title} masaya eklendi.",
                    orderId = activeOrder.Id,
                    totalAmount = activeOrder.TotalAmount
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return StatusCode(500, new { success = false, message = "Günün menüsü eklenirken hata oluştu.", detail = ex.Message });
            }
        }
    }

    // DTO Sınıfları
    public class PartialPaymentRequestDto
    {
        public int TableId { get; set; }
        public decimal PaidAmount { get; set; }
        public string PaymentType { get; set; } = "Nakit";
    }
    public class StatusUpdateDto { public string Status { get; set; } = string.Empty; }
    public class TableTransferDto { public int SourceTableId { get; set; } public int TargetTableId { get; set; } }
    public class CancelReasonDto { public string Reason { get; set; } = string.Empty; }
    public class TableCreateDto { public string TableNumber { get; set; } = string.Empty; }
    public class ProductUpdateDto { public string Name { get; set; } = string.Empty; public decimal Price { get; set; } public string Category { get; set; } = string.Empty; }
    public class ReservationStatusUpdateDto { public string Status { get; set; } = string.Empty; }
    public class StaffMessageCreateDto { public string SenderName { get; set; } = string.Empty; public string Message { get; set; } = string.Empty; }
    public class AddDailyMenuOrderDto
    {
        public int TableId { get; set; }
        public int DailyMenuPackageId { get; set; }
        public int Quantity { get; set; } = 1;
        public string? WaiterName { get; set; }
    }
}