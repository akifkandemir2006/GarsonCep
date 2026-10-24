using GarsonCep.API.Models;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;
using Microsoft.AspNetCore.SignalR;
using GarsonCep.API.Hubs;

var builder = WebApplication.CreateBuilder(args);

// Veritabanı ve Servis Ayarları
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Kök dizin yönlendirmesi ve statik dosyalar
app.MapGet("/", async context =>
{
    context.Response.Redirect("/login.html");
    await Task.CompletedTask;
});

app.UseStaticFiles();
app.UseAuthorization();
app.MapControllers();
app.MapHub<OrderHub>("/orderHub");

// ==========================================
// RESTORAN API ENDPOINTLERİ
// ==========================================

// 1. Tüm Masaları Listele
app.MapGet("/api/Restaurant/tables", async (AppDbContext db) =>
{
    try
    {
        var tables = await db.Tables.OrderBy(t => t.Id).AsNoTracking().ToListAsync();
        return Results.Ok(tables);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 2. Tüm Ürünleri Listele
app.MapGet("/api/Restaurant/products", async (AppDbContext db) =>
{
    try
    {
        var products = await db.Products.Where(p => p.IsAvailable).AsNoTracking().ToListAsync();
        return Results.Ok(products);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 3. Masa Detayları ve Adisyon Siparişlerini Getir (Sadece Kapatılanlar Hariç)
app.MapGet("/api/Restaurant/table-details/{id}", async (int id, AppDbContext db) =>
{
    try
    {
        var table = await db.Tables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        if (table == null) return Results.NotFound(new { message = "Masa bulunamadı." });

        var orders = await db.Orders
            .Where(o => o.TableId == id && o.Status != "Kapatıldı")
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

        return Results.Ok(new { table, orders });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 4. Masanın Hesabını Kapat ve Siparişleri Kapatıldı Yap
app.MapPost("/api/Restaurant/close-table/{id}", async (int id, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        var table = await db.Tables.FindAsync(id);
        if (table == null) return Results.NotFound(new { message = "Masa bulunamadı." });

        table.Status = "Boş";
        table.CurrentTotal = 0;

        var orders = await db.Orders.Where(o => o.TableId == id && o.Status != "Kapatıldı").ToListAsync();
        foreach (var order in orders)
        {
            order.Status = "Kapatıldı";
        }

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Hesap başarıyla kapatıldı.", table });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 5. Masaya Sipariş Ekle / Güncelle
app.MapPost("/api/Restaurant/update-table/{id}", async (int id, TableUpdateDto updateDto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        var table = await db.Tables.FindAsync(id);
        if (table == null) return Results.NotFound(new { message = "Masa bulunamadı." });

        table.CurrentTotal += updateDto.AddedTotal;
        table.Status = updateDto.Status;

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Sipariş başarıyla masaya işlendi.", table });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 6. Mutfak Siparişlerini Listele
app.MapGet("/api/Restaurant/kitchen-orders", async (AppDbContext db) =>
{
    try
    {
        var orders = await db.Orders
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

        return Results.Ok(orders);
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.Message);
    }
});

// 7. Yeni Sipariş Oluştur (Sepetteki her ürünü ayrı birer kayıt olarak mutfağa gönderir)
app.MapPost("/api/Restaurant/create-order", async (OrderCreateDto dto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    if (dto == null || dto.Items == null || dto.Items.Count == 0)
        return Results.BadRequest(new { message = "Geçersiz sipariş verisi." });

    try
    {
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

            db.Orders.Add(order);
        }

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Siparişler mutfağa iletildi." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 8. Sipariş Durumunu Güncelle (Mutfak / Teslimat)
app.MapPost("/api/Restaurant/update-order-status/{id}", async (int id, OrderStatusUpdateDto dto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        var order = await db.Orders.FindAsync(id);
        if (order == null) return Results.NotFound(new { message = "Sipariş bulunamadı." });

        order.Status = string.IsNullOrWhiteSpace(dto?.Status) ? "Hazır" : dto.Status;
        await db.SaveChangesAsync();

        await hubContext.Clients.All.SendAsync("ReceiveOrder", order);

        return Results.Ok(new { message = "Sipariş durumu güncellendi." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 9. Masa Taşıma Endpoint'i
app.MapPost("/api/Restaurant/move-table", async (TableMoveDto dto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        if (dto.SourceTableId == dto.TargetTableId)
            return Results.BadRequest(new { message = "Kaynak ve hedef masa aynı olamaz." });

        var sourceTable = await db.Tables.FindAsync(dto.SourceTableId);
        var targetTable = await db.Tables.FindAsync(dto.TargetTableId);

        if (sourceTable == null || targetTable == null)
            return Results.NotFound(new { message = "Masa bulunamadı." });

        if (targetTable.Status == "Dolu" || targetTable.Status == "Occupied")
            return Results.BadRequest(new { message = "Hedef masa zaten dolu!" });

        var orders = await db.Orders.Where(o => o.TableId == dto.SourceTableId && o.Status != "Kapatıldı").ToListAsync();

        foreach (var order in orders)
        {
            order.TableId = targetTable.Id;
            order.TableNumber = targetTable.TableNumber;
        }

        targetTable.Status = "Dolu";
        targetTable.CurrentTotal = sourceTable.CurrentTotal;

        sourceTable.Status = "Boş";
        sourceTable.CurrentTotal = 0;

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Masa başarıyla taşındı." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 10. Masa Birleştirme Endpoint'i
app.MapPost("/api/Restaurant/merge-tables", async (TableMoveDto dto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        if (dto.SourceTableId == dto.TargetTableId)
            return Results.BadRequest(new { message = "Aynı masalar birleştirilemez." });

        var sourceTable = await db.Tables.FindAsync(dto.SourceTableId);
        var targetTable = await db.Tables.FindAsync(dto.TargetTableId);

        if (sourceTable == null || targetTable == null)
            return Results.NotFound(new { message = "Masa bulunamadı." });

        if (sourceTable.Status == "Boş" || sourceTable.Status == "Empty")
            return Results.BadRequest(new { message = "Kaynak masada aktif hesap bulunmuyor." });

        var orders = await db.Orders.Where(o => o.TableId == dto.SourceTableId && o.Status != "Kapatıldı").ToListAsync();

        foreach (var order in orders)
        {
            order.TableId = targetTable.Id;
            order.TableNumber = targetTable.TableNumber;
        }

        targetTable.Status = "Dolu";
        targetTable.CurrentTotal += sourceTable.CurrentTotal;

        sourceTable.Status = "Boş";
        sourceTable.CurrentTotal = 0;

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Masalar başarıyla birleştirildi." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// 11. Siparişi İptal Et, Nedeni Kaydet ve Masa Boşaltma Kontrolü Yap
app.MapPost("/api/Restaurant/cancel-order/{id}", async (int id, CancelOrderDto dto, AppDbContext db, IHubContext<OrderHub> hubContext) =>
{
    try
    {
        var order = await db.Orders.FindAsync(id);
        if (order == null) return Results.NotFound(new { message = "Sipariş bulunamadı." });

        order.Status = "İptal Edildi";
        order.CancelReason = string.IsNullOrWhiteSpace(dto?.Reason) ? "Belirtilmedi" : dto.Reason;

        var table = await db.Tables.FindAsync(order.TableId);
        if (table != null)
        {
            table.CurrentTotal = Math.Max(0, table.CurrentTotal - order.TotalAmount);

            // İptal edilen bu sipariş hariç masada kalan aktif sipariş sayısını kontrol ediyoruz
            var activeOrdersCount = await db.Orders
                .Where(o => o.TableId == table.Id && o.Id != order.Id && o.Status != "Kapatıldı" && o.Status != "İptal Edildi")
                .CountAsync();

            // Eğer hiç aktif ürün kalmadıysa ya da tutar 0'a eşitse masa Boş durumuna döner
            if (activeOrdersCount == 0 || table.CurrentTotal <= 0)
            {
                table.Status = "Boş";
                table.CurrentTotal = 0;
            }
        }

        await db.SaveChangesAsync();
        await hubContext.Clients.All.SendAsync("ReceiveOrder");

        return Results.Ok(new { message = "Sipariş iptal edildi." });
    }
    catch (Exception ex)
    {
        return Results.Problem(ex.InnerException?.Message ?? ex.Message);
    }
});

// ==========================================
// VERİTABANI BAŞLANGIÇ (SEED) VERİLERİ
// ==========================================
try
{
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.Database.EnsureCreated();

        // Varsayılan Masalar
        if (!context.Tables.Any())
        {
            for (int i = 1; i <= 8; i++)
            {
                context.Tables.Add(new Table { TableNumber = $"Masa {i}", Status = "Boş", CurrentTotal = 0 });
            }
            context.SaveChanges();
        }

        // Menü Ürünleri Seed
        if (!context.Products.Any())
        {
            var menuProducts = new List<Product>
            {
                new Product { Name = "Espresso", Price = 200, Category = "Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Americano", Price = 230, Category = "Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Latte", Price = 250, Category = "Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Cappuccino", Price = 250, Category = "Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Mocha", Price = 310, Category = "Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Iced Americano", Price = 240, Category = "Soğuk Kahveler", IsAvailable = true },
                new Product { Name = "Iced Latte", Price = 260, Category = "Soğuk Kahveler", IsAvailable = true },
                new Product { Name = "Filtre Coffee", Price = 220, Category = "Demleme Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Türk Kahvesi (Double)", Price = 200, Category = "Demleme Sıcak Kahveler", IsAvailable = true },
                new Product { Name = "Matcha Latte", Price = 350, Category = "Matcha Çeşitleri", IsAvailable = true },
                new Product { Name = "Earl Grey Çay", Price = 180, Category = "Sıcak Çaylar", IsAvailable = true },
                new Product { Name = "Pino's Lemonade", Price = 220, Category = "Refreshers İçecekler", IsAvailable = true },
                new Product { Name = "Cheesecake Çeşitleri", Price = 420, Category = "Tatlılar", IsAvailable = true },
                new Product { Name = "Brownie Çeşitleri", Price = 390, Category = "Tatlılar", IsAvailable = true },
                new Product { Name = "Tiramisu", Price = 390, Category = "Tatlılar", IsAvailable = true }
            };

            context.Products.AddRange(menuProducts);
            context.SaveChanges();
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine("Veritabanı seed hatası: " + ex.Message);
}

app.Run();

// ==========================================
// DTO SINIFLARI
// ==========================================
public class TableMoveDto
{
    public int SourceTableId { get; set; }
    public int TargetTableId { get; set; }
}

public class CancelOrderDto
{
    public string Reason { get; set; } = string.Empty;
}

public class OrderCreateDto
{
    public int TableId { get; set; }
    public string TableNumber { get; set; } = string.Empty;
    public string WaiterName { get; set; } = string.Empty;
    public List<OrderItemDto> Items { get; set; } = new();
}

public class OrderItemDto
{
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}