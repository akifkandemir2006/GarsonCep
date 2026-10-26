using GarsonCep.API.Data;
using GarsonCep.API.Hubs;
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
        builder => builder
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

// 6. Endpoint Rotaları
app.MapControllers();
app.MapHub<OrderHub>("/orderHub");

// Ana dizine gelindiğinde index.html'e yönlendirme
app.MapGet("/", async context =>
{
    context.Response.Redirect("/index.html");
    await Task.CompletedTask;
});

app.Run();