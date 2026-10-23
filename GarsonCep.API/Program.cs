using GarsonCep.API.Models;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Data;

var builder = WebApplication.CreateBuilder(args);

// Veritabanı bağlantı ayarı
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// JSON döngü hatasını önleyen ve kontrolcüleri ekleyen yapı
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
    });

builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// ---> HTML/CSS dosyalarımızın (wwwroot) çalışabilmesi için şart olan satır:
app.UseStaticFiles();

app.UseAuthorization();

app.MapControllers();
app.MapHub<GarsonCep.API.Hubs.OrderHub>("/orderHub");

// Uygulama ayağa kalkarken örnek verileri veritabanına basar
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var context = services.GetRequiredService<AppDbContext>();
    DbInitializer.Initialize(context);
}

app.Run();