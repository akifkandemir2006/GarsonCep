using GarsonCep.API.Models;

namespace GarsonCep.API.Services
{
    public interface IRestaurantService
    {
        Task<IEnumerable<Table>> GetAllTablesAsync();
        Task<IEnumerable<Product>> GetAvailableProductsAsync();
        Task<IEnumerable<Category>> GetAllCategoriesAsync();
        Task<IEnumerable<Product>> GetFullMenuAsync();
        Task<object?> GetTableDetailsAsync(int tableId);
        Task<bool> CloseTableAsync(int tableId);
        Task<bool> UpdateTableAsync(int tableId, TableUpdateDto updateDto);
        Task<IEnumerable<object>> GetKitchenOrdersAsync();
        Task<bool> CreateOrderAsync(OrderCreateDto dto);
        Task<bool> UpdateOrderStatusAsync(int orderId, string status);
        Task<(bool Success, string Message)> MoveTableAsync(int sourceTableId, int targetTableId);
        Task<(bool Success, string Message)> MergeTablesAsync(int sourceTableId, int targetTableId);
        Task<bool> CancelOrderAsync(int orderId, string reason);
        Task<bool> DeleteOrderAsync(int orderId);
        Task<(bool Success, string Message, decimal RemainingAmount)> ProcessPartialPaymentAsync(PaymentDto dto);
    }
}