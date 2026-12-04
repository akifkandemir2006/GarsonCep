using GarsonCep.API.Controllers;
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

        // --- Masa Ekleme Metodu (İsim Çakışma Kontrolü Eklenmiş Hali) ---
        public async Task<(bool Success, string Message)> CreateTableAsync(TableCreateDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.TableNumber))
                return (false, "Masa numarası boş olamaz.");

            var existingTable = await _context.Tables
                .FirstOrDefaultAsync(t => t.TableNumber.ToLower() == dto.TableNumber.Trim().ToLower());

            if (existingTable != null)
            {
                return (false, "Bu masa numarası zaten kayıtlı.");
            }

            var newTable = new Table
            {
                TableNumber = dto.TableNumber.Trim(),
                Status = "Boş",
                CurrentTotal = 0
            };

            _context.Tables.Add(newTable);
            await _context.SaveChangesAsync();

            return (true, "Masa başarıyla eklendi.");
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

        // --- Ürün Güncelleme Metodu (Admin Paneli İçin) ---
        public async Task<bool> UpdateProductAsync(int productId, ProductUpdateDto dto)
        {
            var product = await _context.Products.FindAsync(productId);
            if (product == null) return false;

            product.Name = dto.Name;
            product.Price = dto.Price;
            product.Category = dto.Category;

            await _context.SaveChangesAsync();
            return true;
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

            var reservations = await _context.Reservations
                .Where(r => r.TableId == tableId && r.Status == "Bekliyor")
                .OrderBy(r => r.ReservationDate)
                .AsNoTracking()
                .Select(r => new
                {
                    id = r.Id,
                    reservationDate = r.ReservationDate,
                    reservationNote = r.ReservationNote,
                    status = r.Status,
                    createdBy = r.CreatedBy ?? "Personel"
                })
                .ToListAsync();

            return new { table, orders, reservations };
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

        // --- Mutfak ve Teslimat İçin Ürün Bazlı Tiklenebilir Gruplama ---
        public async Task<IEnumerable<object>> GetKitchenOrdersAsync()
        {
            var orders = await _context.Orders
                .Where(o => o.Status != "Kapatıldı" && o.Status != "İptal Edildi")
                .AsNoTracking()
                .OrderBy(o => o.CreatedAt)
                .ToListAsync();

            var groupedOrders = orders
                .GroupBy(o => new { o.TableId, o.TableNumber, o.Status })
                .Select(g => new
                {
                    tableId = g.Key.TableId,
                    tableNumber = g.Key.TableNumber ?? "Masa",
                    status = g.Key.Status ?? "Hazırlanıyor",
                    waiterName = g.First().WaiterName ?? "Personel",
                    createdAt = g.Min(o => o.CreatedAt),
                    items = g.Select(o => new
                    {
                        orderId = o.Id,
                        description = o.ItemsDescription ?? "Ürün açıklaması yok"
                    }).ToList()
                })
                .Cast<object>()
                .ToList();

            return groupedOrders;
        }
        // -------------------------------------------------------------

        // --- OrderCreateDto ve ItemDto Yapısıyla Uyumlu Sipariş Oluşturma Metodu ---
        public async Task<bool> CreateOrderAsync(OrderCreateDto dto)
        {
            if (dto == null || dto.Items == null || dto.Items.Count == 0) return false;

            foreach (var item in dto.Items)
            {
                string description = $"{item.Quantity} x {item.Name}";
                if (!string.IsNullOrWhiteSpace(item.Note))
                {
                    description += $" ({item.Note})";
                }

                var order = new Order
                {
                    TableId = dto.TableId,
                    TableNumber = string.IsNullOrWhiteSpace(dto.TableNumber) ? "Masa" : dto.TableNumber,
                    ItemsDescription = description,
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

        public async Task<ServiceResult> MoveTableAsync(int sourceTableId, int targetTableId)
        {
            if (sourceTableId == targetTableId)
                return new ServiceResult { Success = false, Message = "Kaynak ve hedef masa aynı olamaz." };

            var sourceTable = await _context.Tables.FindAsync(sourceTableId);
            var targetTable = await _context.Tables.FindAsync(targetTableId);

            if (sourceTable == null || targetTable == null)
                return new ServiceResult { Success = false, Message = "Masa bulunamadı." };

            if (targetTable.Status == "Dolu" || targetTable.Status == "Occupied")
                return new ServiceResult { Success = false, Message = "Hedef masa zaten dolu!" };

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
            return new ServiceResult { Success = true, Message = "Masa başarıyla taşındı." };
        }

        public async Task<ServiceResult> MergeTablesAsync(int sourceTableId, int targetTableId)
        {
            if (sourceTableId == targetTableId)
                return new ServiceResult { Success = false, Message = "Aynı masalar birleştirilemez." };

            var sourceTable = await _context.Tables.FindAsync(sourceTableId);
            var targetTable = await _context.Tables.FindAsync(targetTableId);

            if (sourceTable == null || targetTable == null)
                return new ServiceResult { Success = false, Message = "Masa bulunamadı." };

            if (sourceTable.Status == "Boş" || sourceTable.Status == "Empty")
                return new ServiceResult { Success = false, Message = "Kaynak masada aktif hesap bulunmuyor." };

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
            return new ServiceResult { Success = true, Message = "Masalar başarıyla birleştirildi." };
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

        public async Task<PaymentResultDto> PaySelectedOrdersAsync(PayOrdersDto dto)
        {
            var table = await _context.Tables.FindAsync(dto.TableId);
            if (table == null)
                return new PaymentResultDto { Success = false, Message = "Masa bulunamadı.", RemainingAmount = 0 };

            var ordersToPay = await _context.Orders
                .Where(o => dto.OrderIds.Contains(o.Id) && o.TableId == dto.TableId && o.Status != "Kapatıldı")
                .ToListAsync();

            if (!ordersToPay.Any())
                return new PaymentResultDto { Success = false, Message = "Ödenecek geçerli sipariş bulunamadı.", RemainingAmount = table.CurrentTotal };

            decimal paidAmount = ordersToPay.Sum(o => o.TotalAmount);

            foreach (var order in ordersToPay)
            {
                order.Status = "Kapatıldı";
            }

            table.CurrentTotal = Math.Max(0, table.CurrentTotal - paidAmount);

            if (table.CurrentTotal <= 0)
            {
                table.Status = "Boş";
                table.CurrentTotal = 0;
            }

            await _context.SaveChangesAsync();

            return new PaymentResultDto
            {
                Success = true,
                RemainingAmount = table.CurrentTotal,
                Message = $"{paidAmount:F2} ₺ tutarında {dto.PaymentType} ödemesi alındı."
            };
        }

        // --- Rezervasyon Metotları ---
        public async Task<(bool Success, string Message)> CreateReservationAsync(ReservationCreateDto dto)
        {
            if (dto == null || dto.TableId <= 0)
                return (false, "Geçerli bir masa seçmelisiniz.");

            if (dto.ReservationDate == default)
                return (false, "Tarih ve saat bilgisi zorunludur.");

            if (string.IsNullOrWhiteSpace(dto.ReservationNote))
                return (false, "Rezervasyon notu boş olamaz.");

            var minimumAllowedTime = DateTime.Now.AddHours(2);
            if (dto.ReservationDate < minimumAllowedTime)
                return (false, $"Rezervasyon en erken {minimumAllowedTime:dd.MM.yyyy HH:mm} (en az 2 saat sonrası) için oluşturulabilir.");

            var tableExists = await _context.Tables.AnyAsync(t => t.Id == dto.TableId);
            if (!tableExists)
                return (false, "Seçilen masa bulunamadı.");

            var windowStart = dto.ReservationDate.AddHours(-2);
            var windowEnd = dto.ReservationDate.AddHours(2);

            var hasConflict = await _context.Reservations
                .AsNoTracking()
                .AnyAsync(r => r.TableId == dto.TableId
                              && r.Status == "Bekliyor"
                              && r.ReservationDate >= windowStart
                              && r.ReservationDate <= windowEnd);

            if (hasConflict)
                return (false, "Seçilen saat aralığında bu masa için zaten aktif bir rezervasyon bulunuyor.");

            var reservation = new Reservation
            {
                TableId = dto.TableId,
                ReservationDate = dto.ReservationDate,
                ReservationNote = dto.ReservationNote.Trim(),
                Status = "Bekliyor",
                CreatedBy = string.IsNullOrWhiteSpace(dto.CreatedBy) ? "Personel" : dto.CreatedBy.Trim(),
                CreatedAt = DateTime.Now
            };

            _context.Reservations.Add(reservation);
            await _context.SaveChangesAsync();

            return (true, $"Masa {dto.ReservationDate:dd.MM.yyyy HH:mm} tarihine rezerve edildi.");
        }

        public async Task<IEnumerable<ReservationInfoDto>> GetTableReservationsAsync(int tableId)
        {
            return await _context.Reservations
                .Where(r => r.TableId == tableId && r.Status == "Bekliyor")
                .OrderBy(r => r.ReservationDate)
                .AsNoTracking()
                .Select(r => new ReservationInfoDto
                {
                    Id = r.Id,
                    ReservationDate = r.ReservationDate,
                    ReservationNote = r.ReservationNote,
                    Status = r.Status,
                    CreatedBy = r.CreatedBy
                })
                .ToListAsync();
        }

        public async Task<bool> UpdateReservationStatusAsync(int reservationId, string status)
        {
            var reservation = await _context.Reservations.FindAsync(reservationId);
            if (reservation == null) return false;

            reservation.Status = string.IsNullOrWhiteSpace(status) ? "Tamamlandı" : status.Trim();
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteReservationAsync(int reservationId)
        {
            var reservation = await _context.Reservations.FindAsync(reservationId);
            if (reservation == null) return false;

            _context.Reservations.Remove(reservation);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}