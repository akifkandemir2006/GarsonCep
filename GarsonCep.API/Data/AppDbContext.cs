using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Models;

namespace GarsonCep.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Table> Tables { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Reservation> Reservations { get; set; }
        public DbSet<StaffMessage> StaffMessages { get; set; }
        public DbSet<StockItem> StockItems { get; set; }
        public DbSet<StockMovement> StockMovements { get; set; }
        public DbSet<ProductStockRecipe> ProductStockRecipes { get; set; }
        public DbSet<DailyMenuPackage> DailyMenuPackages { get; set; }
        public DbSet<DailyMenuPackageItem> DailyMenuPackageItems { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            base.OnConfiguring(optionsBuilder);

            // PendingModelChangesWarning uyarısını bastırmak için
            optionsBuilder.ConfigureWarnings(warnings =>
                warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning));
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Garson" }
            );

            modelBuilder.Entity<User>().HasData(
                new User
                {
                    Id = 1,
                    Username = "admin",
                    FullName = "Sistem Yöneticisi",
                    PasswordHash = "123",
                    PinCode = "1234",
                    RoleId = 1,
                    IsActive = true
                }
            );

            modelBuilder.Entity<Product>()
                .HasOne(p => p.StockItem)
                .WithMany()
                .HasForeignKey(p => p.StockItemId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<StockMovement>()
                .HasOne(m => m.StockItem)
                .WithMany(s => s.Movements)
                .HasForeignKey(m => m.StockItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DailyMenuPackage>()
                .HasMany(p => p.Items)
                .WithOne(i => i.DailyMenuPackage)
                .HasForeignKey(i => i.DailyMenuPackageId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DailyMenuPackageItem>()
                .HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OrderItem>()
                .HasOne(oi => oi.DailyMenuPackage)
                .WithMany()
                .HasForeignKey(oi => oi.DailyMenuPackageId)
                .OnDelete(DeleteBehavior.SetNull);
        }
    }
}