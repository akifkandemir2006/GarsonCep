using GarsonCep.API.Controllers;
using GarsonCep.API.Models;

namespace GarsonCep.API.Services
{
    public interface IRestaurantService
    {
        Task<IEnumerable<Table>> GetAllTablesAsync();
        Task<(bool Success, string Message)> CreateTableAsync(TableCreateDto dto);
        Task<IEnumerable<Product>> GetAvailableProductsAsync();
        Task<IEnumerable<Category>> GetAllCategoriesAsync();
        Task<IEnumerable<Product>> GetFullMenuAsync();

        // ✨ Ürün güncelleme metot imzası:
        Task<bool> UpdateProductAsync(int productId, ProductUpdateDto dto);

        Task<object?> GetTableDetailsAsync(int tableId);
        Task<bool> CloseTableAsync(int tableId);
        Task<bool> UpdateTableAsync(int tableId, TableUpdateDto updateDto);
        Task<IEnumerable<object>> GetKitchenOrdersAsync();
        Task<bool> CreateOrderAsync(OrderCreateDto dto);
        Task<bool> UpdateOrderStatusAsync(int orderId, string status);
        Task<ServiceResult> MoveTableAsync(int sourceTableId, int targetTableId);
        Task<ServiceResult> MergeTablesAsync(int sourceTableId, int targetTableId);
        Task<bool> CancelOrderAsync(int orderId, string reason);
        Task<bool> DeleteOrderAsync(int orderId);
        Task<PaymentResultDto> PaySelectedOrdersAsync(PayOrdersDto dto);

        // Rezervasyon metotları
        Task<(bool Success, string Message)> CreateReservationAsync(ReservationCreateDto dto);
        Task<IEnumerable<ReservationInfoDto>> GetTableReservationsAsync(int tableId);
        Task<bool> UpdateReservationStatusAsync(int reservationId, string status);
        Task<bool> DeleteReservationAsync(int reservationId);
    }
}