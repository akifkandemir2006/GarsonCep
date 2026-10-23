using GarsonCep.API.Models;
using Microsoft.EntityFrameworkCore;

namespace GarsonCep.API.Data
{
    public static class DbInitializer
    {
        public static void Initialize(AppDbContext context)
        {
            context.Database.EnsureCreated();

            // 1. Rolleri kontrol et / ekle
            if (!context.Roles.Any())
            {
                context.Roles.AddRange(
                    new Role { RoleName = "Admin" },
                    new Role { RoleName = "Garson" },
                    new Role { RoleName = "Barista" }
                );
                context.SaveChanges();
            }

            // Roller eklenmişse ID'lerini güvenle alabilmek için değişkenlere atayalım
            var adminRole = context.Roles.FirstOrDefault(r => r.RoleName == "Admin");
            var waiterRole = context.Roles.FirstOrDefault(r => r.RoleName == "Garson");

            // 2. Eski kullanıcıları temizle ve yeni istenen kullanıcıları ekle (Eğer henüz eklenmediyseler)
            // Sadece Akif, vahab ve alican kullanıcılarının veritabanında olmasını sağlıyoruz:
            var currentUsers = context.Users.ToList();

            // Eğer veritabanındaki kullanıcılar tam olarak istenen liste değilse güncelleyelim
            bool userCheck = currentUsers.Any(u => u.Username == "Akif") &&
                             currentUsers.Any(u => u.Username == "vahab") &&
                             currentUsers.Any(u => u.Username == "alican");

            if (!userCheck || currentUsers.Count != 3)
            {
                // Eski tüm kullanıcıları temizle
                context.Users.RemoveRange(currentUsers);
                context.SaveChanges();

                // Yeni 3 kullanıcıyı ekle
                context.Users.AddRange(
                    new User { Username = "Akif", PasswordHash = "1234", FullName = "Akif (Admin)", RoleId = adminRole != null ? adminRole.Id : 1 },
                    new User { Username = "vahab", PasswordHash = "1234", PinCode = "1111", FullName = "Vahab Garson", RoleId = waiterRole != null ? waiterRole.Id : 2 },
                    new User { Username = "alican", PasswordHash = "1234", PinCode = "2222", FullName = "Alican Garson", RoleId = waiterRole != null ? waiterRole.Id : 2 }
                );
                context.SaveChanges();
            }

            // 3. Masalar (Eğer hiç masa yoksa ekle)
            if (!context.Tables.Any())
            {
                context.Tables.AddRange(
                    new Table { TableNumber = "Masa 1", Status = "Boş" },
                    new Table { TableNumber = "Masa 2", Status = "Boş" },
                    new Table { TableNumber = "Masa 3", Status = "Boş" },
                    new Table { TableNumber = "Teras 1", Status = "Boş" }
                );
                context.SaveChanges();
            }

            // 4. Menü Ürünleri (Eğer hiç ürün yoksa ekle)
            if (!context.Products.Any())
            {
                context.Products.AddRange(
                    new Product { Name = "Adana Kebap", Price = 350.00m, Category = "Yemekler" },
                    new Product { Name = "Lahmacun", Price = 90.00m, Category = "Yemekler" },
                    new Product { Name = "Türk Kahvesi", Price = 50.00m, Category = "İçecekler" },
                    new Product { Name = "Kola", Price = 40.00m, Category = "İçecekler" }
                );
                context.SaveChanges();
            }
        }
    }
}