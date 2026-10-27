using GarsonCep.API.Data;
using GarsonCep.API.Hubs;
using GarsonCep.API.Models;
using GarsonCep.API.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Veritabanı (DbContext) Bağlantısı
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. Servis Katmanının Dependency Injection (DI) Kaydı
builder.Services.AddScoped<IRestaurantService, RestaurantService>();

// 3. Controller ve API Desteği
builder.Services.AddControllers();

// 4. SignalR Desteği
builder.Services.AddSignalR();

// CORS Ayarları (Frontend ile haberleşme için)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll",
        policy => policy
            .AllowAnyOrigin()
            .AllowAnyMethod()
            .AllowAnyHeader());
});

var app = builder.Build();

// 5. Middleware Pipeline
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
app.UseStaticFiles(); // wwwroot (html, css, js dosyaları için)
app.UseRouting();
app.UseCors("AllowAll");
app.UseAuthorization();

// 6. Uygulama Başlarken Admin, Roller, Masalar ve Detaylı Menü Ürünlerini Otomatik Oluşturma (Seed Data)
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

    try
    {
        // Veritabanının ve tabloların eksiksiz var olduğundan emin oluyoruz
        context.Database.EnsureCreated();

        // Roller yoksa ekle
        if (!context.Roles.Any())
        {
            context.Roles.AddRange(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Garson" }
            );
            context.SaveChanges();
            Console.WriteLine("--> Roller veritabanına eklendi.");
        }

        // Admin kullanıcısı kontrolü ve eklenmesi / güncellenmesi
        var adminUser = context.Users.FirstOrDefault(u => u.Username == "admin");
        if (adminUser == null)
        {
            context.Users.Add(new User
            {
                Username = "admin",
                FullName = "Sistem Yöneticisi",
                PasswordHash = "123",
                PinCode = "1234",
                RoleId = 1,
                IsActive = true,
                CreatedAt = DateTime.Now
            });
            context.SaveChanges();
            Console.WriteLine("--> Admin kullanıcısı veritabanına başarıyla eklendi!");
        }
        else
        {
            if (adminUser.PasswordHash != "123" || !adminUser.IsActive)
            {
                adminUser.PasswordHash = "123";
                adminUser.IsActive = true;
                context.SaveChanges();
                Console.WriteLine("--> Admin kullanıcısı bilgileri güncellendi.");
            }
        }

        // Masalar hiç yoksa başlangıç masaları ekle
        if (!context.Tables.Any())
        {
            context.Tables.AddRange(
                new Table { TableNumber = "Masa 1", Status = "Boş" },
                new Table { TableNumber = "Masa 2", Status = "Boş" },
                new Table { TableNumber = "Masa 3", Status = "Boş" },
                new Table { TableNumber = "Masa 4", Status = "Boş" }
            );
            context.SaveChanges();
            Console.WriteLine("--> Varsayılan masalar veritabanına eklendi.");
        }

        // Menü ürünleri hiç yoksa güncel menüyü ekle
        if (!context.Products.Any())
        {
            context.Products.AddRange(
                // SICAK KAHVELER
                new Product { Name = "Espresso", Category = "Sıcak Kahveler", Price = 200.00m },
                new Product { Name = "Double Espresso", Category = "Sıcak Kahveler", Price = 230.00m },
                new Product { Name = "Americano", Category = "Sıcak Kahveler", Price = 230.00m },
                new Product { Name = "Latte", Category = "Sıcak Kahveler", Price = 250.00m },
                new Product { Name = "Cortado", Category = "Sıcak Kahveler", Price = 260.00m },
                new Product { Name = "Flat White", Category = "Sıcak Kahveler", Price = 280.00m },
                new Product { Name = "Cappuccino", Category = "Sıcak Kahveler", Price = 250.00m },
                new Product { Name = "Pino's Latte", Category = "Sıcak Kahveler", Price = 340.00m },
                new Product { Name = "Lotus Latte", Category = "Sıcak Kahveler", Price = 310.00m },
                new Product { Name = "Vanilla Latte", Category = "Sıcak Kahveler", Price = 310.00m },
                new Product { Name = "Coco Latte", Category = "Sıcak Kahveler", Price = 310.00m },
                new Product { Name = "Caramel Latte", Category = "Sıcak Kahveler", Price = 310.00m },
                new Product { Name = "Mocha", Category = "Sıcak Kahveler", Price = 310.00m },
                new Product { Name = "White Chocolate Mocha", Category = "Sıcak Kahveler", Price = 310.00m },

                // SOĞUK KAHVELER
                new Product { Name = "Freddo Espresso", Category = "Soğuk Kahveler", Price = 240.00m },
                new Product { Name = "Vanilla Frappe", Category = "Soğuk Kahveler", Price = 350.00m },
                new Product { Name = "Iced Americano", Category = "Soğuk Kahveler", Price = 240.00m },
                new Product { Name = "Iced Latte", Category = "Soğuk Kahveler", Price = 260.00m },
                new Product { Name = "Iced Flat White", Category = "Soğuk Kahveler", Price = 290.00m },
                new Product { Name = "Iced Pino's Latte", Category = "Soğuk Kahveler", Price = 350.00m },
                new Product { Name = "Iced Lotus Latte", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced Vanilla Latte", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced Coconut Latte", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced Caramel Latte", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced Mocha", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced White Chocolate", Category = "Soğuk Kahveler", Price = 320.00m },
                new Product { Name = "Iced Strawberry Latte", Category = "Soğuk Kahveler", Price = 330.00m },
                new Product { Name = "Iced Framboise Latte", Category = "Soğuk Kahveler", Price = 350.00m },
                new Product { Name = "Iced Irish", Category = "Soğuk Kahveler", Price = 350.00m },
                new Product { Name = "Affagato", Category = "Soğuk Kahveler", Price = 350.00m },

                // DEMLEME SICAK KAHVELER
                new Product { Name = "Filtre Coffee", Category = "Demleme Sıcak Kahveler", Price = 220.00m },
                new Product { Name = "v60 Filtre Coffee", Category = "Demleme Sıcak Kahveler", Price = 330.00m },
                new Product { Name = "Türk Kahvesi (Double)", Category = "Demleme Sıcak Kahveler", Price = 200.00m },

                // DEMLEME SOĞUK KAHVELER
                new Product { Name = "Iced Filtre Coffee", Category = "Demleme Soğuk Kahveler", Price = 220.00m },
                new Product { Name = "Iced v60 Filtre Coffee", Category = "Demleme Soğuk Kahveler", Price = 340.00m },
                new Product { Name = "Cold Brew", Category = "Demleme Soğuk Kahveler", Price = 240.00m },

                // MATCHA ÇEŞİTLERİ
                new Product { Name = "Matcha Latte", Category = "Matcha Çeşitleri", Price = 350.00m },
                new Product { Name = "Strawberry Matcha Latte", Category = "Matcha Çeşitleri", Price = 400.00m },
                new Product { Name = "Vanilla Matcha Latte", Category = "Matcha Çeşitleri", Price = 400.00m },
                new Product { Name = "Blue Matcha", Category = "Matcha Çeşitleri", Price = 400.00m },
                new Product { Name = "Pink Matcha", Category = "Matcha Çeşitleri", Price = 400.00m },

                // REFRESHER İÇECEKLER
                new Product { Name = "Pino's Lemonade", Category = "Refresher İçecekler", Price = 220.00m },
                new Product { Name = "Strawberry Lemonade", Category = "Refresher İçecekler", Price = 250.00m },
                new Product { Name = "Karadut Suyu", Category = "Refresher İçecekler", Price = 240.00m },
                new Product { Name = "Cool Lime", Category = "Refresher İçecekler", Price = 300.00m },
                new Product { Name = "Orange Mango", Category = "Refresher İçecekler", Price = 300.00m },
                new Product { Name = "Watermelon", Category = "Refresher İçecekler", Price = 300.00m },
                new Product { Name = "Grass (Kuzukulağı)", Category = "Refresher İçecekler", Price = 400.00m },
                new Product { Name = "Hulk (ekşi tatlı yeşil)", Category = "Refresher İçecekler", Price = 400.00m },
                new Product { Name = "Soda", Category = "Refresher İçecekler", Price = 200.00m },

                // SICAK ÇAYLAR
                new Product { Name = "Bitki Çayları", Category = "Sıcak Çaylar", Price = 230.00m },
                new Product { Name = "Earl Grey Çay", Category = "Sıcak Çaylar", Price = 180.00m },

                // SOĞUK ÇAYLAR
                new Product { Name = "Berry Hibiscus", Category = "Soğuk Çaylar", Price = 300.00m },
                new Product { Name = "Summer Sun", Category = "Soğuk Çaylar", Price = 300.00m },
                new Product { Name = "Mango Strawberry", Category = "Soğuk Çaylar", Price = 300.00m },
                new Product { Name = "Şeftali", Category = "Soğuk Çaylar", Price = 300.00m },

                // FROZEN İÇECEKLER
                new Product { Name = "Çilek Frozen", Category = "Frozen İçecekler", Price = 350.00m },
                new Product { Name = "Şeftali Frozen", Category = "Frozen İçecekler", Price = 350.00m },

                // ÇOCUKLAR İÇİN
                new Product { Name = "Chocomel", Category = "Çocuklar İçin", Price = 220.00m },

                // TATLILAR
                new Product { Name = "Brownie çeşitleri", Category = "Tatlılar", Price = 390.00m },
                new Product { Name = "Cheesecake çeşitleri", Category = "Tatlılar", Price = 420.00m },
                new Product { Name = "Tart çeşitleri", Category = "Tatlılar", Price = 420.00m },
                new Product { Name = "Badem Sütlü Muhallebi", Category = "Tatlılar", Price = 250.00m },
                new Product { Name = "Tiramisu", Category = "Tatlılar", Price = 390.00m },
                new Product { Name = "Nutellalı Profiterol", Category = "Tatlılar", Price = 320.00m },
                new Product { Name = "Badem Unlu Çilekli Rulo", Category = "Tatlılar", Price = 420.00m },
                new Product { Name = "Çilekli Fıstıklı Fraisier", Category = "Tatlılar", Price = 420.00m },
                new Product { Name = "Meyve Bardağı", Category = "Tatlılar", Price = 200.00m },
                new Product { Name = "Meyve Tabağı", Category = "Tatlılar", Price = 350.00m },
                new Product { Name = "Kup çeşitleri", Category = "Tatlılar", Price = 200.00m },
                new Product { Name = "Magnolia", Category = "Tatlılar", Price = 390.00m },
                new Product { Name = "Pino's günlük spesiyali", Category = "Tatlılar", Price = 420.00m },

                // EKSTRALAR
                new Product { Name = "Extra Şurup", Category = "Ekstralar", Price = 70.00m },
                new Product { Name = "Bitkisel Süt", Category = "Ekstralar", Price = 80.00m },
                new Product { Name = "Extra Shot", Category = "Ekstralar", Price = 70.00m }
            );
            context.SaveChanges();
            Console.WriteLine("--> Güncel menü ürünleri veritabanına eklendi.");
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"--> Veritabanı başlatma hatası: {ex.Message}");
    }
}

// 7. Endpoint Rotaları
app.MapControllers();
app.MapHub<OrderHub>("/orderHub");

// Ana dizine gelindiğinde index.html'e yönlendirme
app.MapGet("/", async context =>
{
    context.Response.Redirect("/index.html");
    await Task.CompletedTask;
});

app.Run();