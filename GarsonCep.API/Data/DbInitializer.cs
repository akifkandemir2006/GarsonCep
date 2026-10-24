using System.Linq;
using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Models;

namespace GarsonCep.API.Data
{
    public static class DbInitializer
    {
        public static void Initialize(AppDbContext context)
        {
            context.Database.EnsureCreated();

            // Eğer roller veritabanında yoksa ekle
            if (!context.Roles.Any())
            {
                context.Roles.AddRange(
                    new Role { Name = "Admin" },
                    new Role { Name = "Garson" }
                );
                context.SaveChanges();
            }
        }
    }
}