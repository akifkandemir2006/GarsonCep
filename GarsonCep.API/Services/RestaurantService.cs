using GarsonCep.API.Data;
using GarsonCep.API.Models;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Services
{
    public class RestaurantService : IRestaurantService
    {
        private readonly AppDbContext _context;

        public RestaurantService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Table>> GetAllTablesAsync()
        {
            return await _context.Tables.OrderBy(t => t.Id).AsNoTracking().ToListAsync();
        }

        public async Task<IEnumerable<Product>> GetAvailableProductsAsync()
        {
            return await _context.Products.AsNoTracking().ToListAsync();
        }

        public async Task<IEnumerable<Category>> GetAllCategoriesAsync()
        {
            return await _context.Categories.AsNoTracking().ToListAsync();
        }

        public async Task<IEnumerable<Product>> GetFullMenuAsync()
        {
            return await _context.Products.AsNoTracking().ToListAsync();
        }

        public async Task<object?> GetTableDetailsAsync(int tableId)
        {
            var table = await _context.Tables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tableId);
            if (table == null) return null;

            var orders = await _context.Orders
                .Where(o => o.TableId == tableId && o.Status != "Kapatıldı")
                .OrderByDescending(o => o.CreatedAt)
                .AsNoTracking()
                .Select(o => new
                {
                    id = o.Id,
                    tableId = o.TableId,
                    tableNumber = o.TableNumber ?? "Masa",
                    itemsDescription = o.ItemsDescription ?? "Ürün açıklaması yok",
                    totalAmount = o.TotalAmount,
                    waiterName = o.WaiterName ?? "Personel",
                    status = o.Status ?? "Hazırlanıyor",
                    createdAt = o.CreatedAt
                })
                .ToListAsync();

            return new { table, orders };
        }

        public async Task<bool> CloseTableAsync(int tableId)
        {
            var table = await _context.Tables.FindAsync(tableId);
            if (table == null) return false;

            table.Status = "Boş";
            table.CurrentTotal = 0;

            var orders = await _context.Orders.Where(o => o.TableId == tableId && o.Status != "Kapatıldı").ToListAsync();
            foreach (var order in orders)
            {
                order.Status = "Kapatıldı";
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateTableAsync(int tableId, TableUpdateDto updateDto)
        {
            var table = await _context.Tables.FindAsync(tableId);
            if (table == null) return false;

            table.CurrentTotal += updateDto.AddedTotal;
            table.Status = updateDto.Status;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<IEnumerable<object>> GetKitchenOrdersAsync()
        {
            return await _context.Orders
                .Where(o => o.Status != "Kapatıldı" && o.Status != "İptal Edildi")
                .AsNoTracking()
                .OrderByDescending(o => o.Id)
                .Select(o => new
                {
                    id = o.Id,
                    tableId = o.TableId,
                    tableNumber = o.TableNumber ?? "Masa",
                    itemsDescription = o.ItemsDescription ?? "Ürün açıklaması yok",
                    totalAmount = o.TotalAmount,
                    waiterName = o.WaiterName ?? "Personel",
                    status = o.Status ?? "Hazırlanıyor",
                    createdAt = o.CreatedAt
                })
                .ToListAsync();
        }

        public async Task<bool> CreateOrderAsync(OrderCreateDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0) return false;

            foreach (var item in dto.Items)
            {
                var order = new Order
                {
                    TableId = dto.TableId,
                    TableNumber = string.IsNullOrWhiteSpace(dto.TableNumber) ? "Masa" : dto.TableNumber,
                    ItemsDescription = $"{item.Quantity} x {item.Name}",
                    TotalAmount = item.Price * item.Quantity,
                    WaiterName = string.IsNullOrWhiteSpace(dto.WaiterName) ? "Personel" : dto.WaiterName,
                    Status = "Hazırlanıyor",
                    CreatedAt = DateTime.Now
                };

                _context.Orders.Add(order);
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateOrderStatusAsync(int orderId, string status)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return false;

            order.Status = string.IsNullOrWhiteSpace(status) ? "Hazır" : status;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<(bool Success, string Message)> MoveTableAsync(int sourceTableId, int targetTableId)
        {
            if (sourceTableId == targetTableId)
                return (false, "Kaynak ve hedef masa aynı olamaz.");

            var sourceTable = await _context.Tables.FindAsync(sourceTableId);
            var targetTable = await _context.Tables.FindAsync(targetTableId);

            if (sourceTable == null || targetTable == null)
                return (false, "Masa bulunamadı.");

            if (targetTable.Status == "Dolu" || targetTable.Status == "Occupied")
                return (false, "Hedef masa zaten dolu!");

            var orders = await _context.Orders.Where(o => o.TableId == sourceTableId && o.Status != "Kapatıldı").ToListAsync();

            foreach (var order in orders)
            {
                order.TableId = targetTable.Id;
                order.TableNumber = targetTable.TableNumber;
            }

            targetTable.Status = "Dolu";
            targetTable.CurrentTotal = sourceTable.CurrentTotal;

            sourceTable.Status = "Boş";
            sourceTable.CurrentTotal = 0;

            await _context.SaveChangesAsync();
            return (true, "Masa başarıyla taşındı.");
        }

        public async Task<(bool Success, string Message)> MergeTablesAsync(int sourceTableId, int targetTableId)
        {
            if (sourceTableId == targetTableId)
                return (false, "Aynı masalar birleştirilemez.");

            var sourceTable = await _context.Tables.FindAsync(sourceTableId);
            var targetTable = await _context.Tables.FindAsync(targetTableId);

            if (sourceTable == null || targetTable == null)
                return (false, "Masa bulunamadı.");

            if (sourceTable.Status == "Boş" || sourceTable.Status == "Empty")
                return (false, "Kaynak masada aktif hesap bulunmuyor.");

            var orders = await _context.Orders.Where(o => o.TableId == sourceTableId && o.Status != "Kapatıldı").ToListAsync();

            foreach (var order in orders)
            {
                order.TableId = targetTable.Id;
                order.TableNumber = targetTable.TableNumber;
            }

            targetTable.Status = "Dolu";
            targetTable.CurrentTotal += sourceTable.CurrentTotal;

            sourceTable.Status = "Boş";
            sourceTable.CurrentTotal = 0;

            await _context.SaveChangesAsync();
            return (true, "Masalar başarıyla birleştirildi.");
        }

        public async Task<bool> CancelOrderAsync(int orderId, string reason)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return false;

            order.Status = "İptal Edildi";
            order.CancelReason = string.IsNullOrWhiteSpace(reason) ? "Belirtilmedi" : reason;

            var table = await _context.Tables.FindAsync(order.TableId);
            if (table != null)
            {
                table.CurrentTotal = Math.Max(0, table.CurrentTotal - order.TotalAmount);

                var activeOrdersCount = await _context.Orders
                    .Where(o => o.TableId == table.Id && o.Id != order.Id && o.Status != "Kapatıldı" && o.Status != "İptal Edildi")
                    .CountAsync();

                if (activeOrdersCount == 0 || table.CurrentTotal <= 0)
                {
                    table.Status = "Boş";
                    table.CurrentTotal = 0;
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteOrderAsync(int orderId)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order == null) return false;

            _context.Orders.Remove(order);
            await _context.SaveChangesAsync();
            return true;
        }

        // --- Yeni Eklenen Parçalı Ödeme Metodu ---
        public async Task<(bool Success, string Message, decimal RemainingAmount)> ProcessPartialPaymentAsync(PaymentDto dto)
        {
            var table = await _context.Tables.FindAsync(dto.TableId);
            if (table == null) return (false, "Masa bulunamadı.", 0);

            if (dto.PaidAmount <= 0)
                return (false, "Geçersiz ödeme tutarı.", table.CurrentTotal);

            if (dto.PaidAmount > table.CurrentTotal)
                return (false, "Ödenen tutar masa toplamından büyük olamaz.", table.CurrentTotal);

            // Kalan tutarı düş
            table.CurrentTotal -= dto.PaidAmount;

            // Eğer bakiye tamamen sıfırlandıysa masayı otomatik kapat
            if (table.CurrentTotal <= 0)
            {
                table.Status = "Boş";
                table.CurrentTotal = 0;

                var orders = await _context.Orders.Where(o => o.TableId == dto.TableId && o.Status != "Kapatıldı").ToListAsync();
                foreach (var order in orders)
                {
                    order.Status = "Kapatıldı";
                }
            }

            await _context.SaveChangesAsync();
            return (true, $"Ödeme başarıyla alındı ({dto.PaymentType}).", table.CurrentTotal);
        }
        // ----------------------------------------
    }
}