using ERP.Application.Common.Interfaces;
using ERP.Application.DTOs.Inventory;
using ERP.Domain.Entities;
using ERP.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ERP.Application.Services
{
    public class InventoryService : IInventoryService
    {
        private readonly IInventoryRepository _inventoryRepository;
        private readonly ICurrentUserService _currentUserService;

        public InventoryService(
            IInventoryRepository inventoryRepository,
            ICurrentUserService currentUserService)
        {
            _inventoryRepository = inventoryRepository;
            _currentUserService = currentUserService;
        }

        public async Task<InventoryItemDto> GetByIdAsync(Guid id)
        {
            var item = await _inventoryRepository.GetByIdAsync(id);
            if (item == null)
                throw new KeyNotFoundException($"Inventory item with ID {id} not found.");

            return MapToDto(item);
        }

        public async Task<List<InventoryItemDto>> GetAllAsync()
        {
            var items = await _inventoryRepository.GetAllAsync();
            return items.Select(MapToDto).ToList();
        }

        public async Task<InventoryItemDto> CreateAsync(CreateInventoryItemRequest request, Guid userId)
        {
            // Validate user has Editor role
            if (!_currentUserService.IsInRole("Editor"))
                throw new UnauthorizedAccessException("User does not have permission to create inventory items.");

            var item = new InventoryItem
            {
                Id = Guid.NewGuid(),
                Name = request.Name,
                Description = request.Description,
                Color = request.Color,
                Type = request.Type,
                CreatedById = userId,
                CreatedAt = DateTime.UtcNow
            };

            item.SetSuppliers(request.Suppliers);
            item.SetManufacturers(request.Manufacturers);

            await _inventoryRepository.AddAsync(item);
            return MapToDto(item);
        }

        public async Task<InventoryItemDto> UpdateAsync(Guid id, UpdateInventoryItemRequest request)
        {
            // Validate user has Editor role
            if (!_currentUserService.IsInRole("Editor"))
                throw new UnauthorizedAccessException("User does not have permission to update inventory items.");

            var item = await _inventoryRepository.GetByIdAsync(id);
            if (item == null)
                throw new KeyNotFoundException($"Inventory item with ID {id} not found.");

            item.Name = request.Name;
            item.Description = request.Description;
            item.Color = request.Color;
            item.Type = request.Type;
            item.UpdatedAt = DateTime.UtcNow;

            item.SetSuppliers(request.Suppliers);
            item.SetManufacturers(request.Manufacturers);

            await _inventoryRepository.UpdateAsync(item);
            return MapToDto(item);
        }

        public async Task<bool> DeleteAsync(Guid id)
        {
            // Validate user has Editor role
            if (!_currentUserService.IsInRole("Editor"))
                throw new UnauthorizedAccessException("User does not have permission to delete inventory items.");

            var item = await _inventoryRepository.GetByIdAsync(id);
            if (item == null)
                return false;

            await _inventoryRepository.DeleteAsync(item);
            return true;
        }

        private InventoryItemDto MapToDto(InventoryItem item)
        {
            return new InventoryItemDto
            {
                Id = item.Id,
                Name = item.Name,
                Description = item.Description,
                Color = item.Color,
                Type = item.Type,
                Suppliers = item.GetSuppliers(),
                Manufacturers = item.GetManufacturers(),
                CreatedAt = item.CreatedAt,
                CreatedBy = item.CreatedBy?.Email ?? "Unknown"
            };
        }
    }
}
