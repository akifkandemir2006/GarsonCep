using GarsonCep.API.Controllers;
using GarsonCep.API.Models;

namespace GarsonCep.API.Services
{
    public interface IRestaurantService
    {
        Task<IEnumerable<Table>> GetAllTablesAsync();

        // --- Yeni Masa Ekleme İmzası ---
        Task<(bool Success, string Message)> CreateTableAsync(TableCreateDto dto);

        Task<IEnumerable<Product>> GetAvailableProductsAsync();
        Task<IEnumerable<Category>> GetAllCategoriesAsync();
        Task<IEnumerable<Product>> GetFullMenuAsync();
        Task<object?> GetTableDetailsAsync(int tableId);
        Task<bool> CloseTableAsync(int tableId);
        Task<bool> UpdateTableAsync(int tableId, TableUpdateDto updateDto);
        Task<IEnumerable<object>> GetKitchenOrdersAsync();
        Task<bool> CreateOrderAsync(OrderCreateDto dto);
        Task<bool> UpdateOrderStatusAsync(int orderId, string status);

        // Servis sınıfınızdaki ServiceResult dönen imzalarla birebir uyumlu hale getirildi:
        Task<ServiceResult> MoveTableAsync(int sourceTableId, int targetTableId);
        Task<ServiceResult> MergeTablesAsync(int sourceTableId, int targetTableId);

        Task<bool> CancelOrderAsync(int orderId, string reason);
        Task<bool> DeleteOrderAsync(int orderId);

        // Sipariş bazlı parçalı ödeme imzası:
        Task<PaymentResultDto> PaySelectedOrdersAsync(PayOrdersDto dto);
    }
}