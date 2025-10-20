using ERP.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Domain.Interfaces
{
    public interface IInventoryRepository
    {
        Task<InventoryItem?> GetByIdAsync(Guid id);
        Task<List<InventoryItem>> GetAllAsync();
        Task AddAsync(InventoryItem item);
        Task UpdateAsync(InventoryItem item);
        Task DeleteAsync(InventoryItem item);
    }
}
