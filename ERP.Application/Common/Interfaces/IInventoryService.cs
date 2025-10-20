using ERP.Application.DTOs.Inventory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Application.Common.Interfaces
{
    public interface IInventoryService
    {
        Task<InventoryItemDto> GetByIdAsync(Guid id);
        Task<List<InventoryItemDto>> GetAllAsync();
        Task<InventoryItemDto> CreateAsync(CreateInventoryItemRequest request, Guid userId);
        Task<InventoryItemDto> UpdateAsync(Guid id, UpdateInventoryItemRequest request);
        Task<bool> DeleteAsync(Guid id);
    }
}
