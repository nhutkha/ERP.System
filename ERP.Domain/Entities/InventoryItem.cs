using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ERP.Domain.Entities
{
    public class InventoryItem
    {
        public Guid Id { get; set; }

        [Required]
        [MaxLength(255)]
        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        [MaxLength(50)]
        public string Color { get; set; } = string.Empty;

        [MaxLength(100)]
        public string Type { get; set; } = string.Empty;

        // JSON serialized lists for simplicity
        public string SuppliersJson { get; set; } = "[]";
        public string ManufacturersJson { get; set; } = "[]";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
        public Guid CreatedById { get; set; }

        // Navigation property
        public virtual User CreatedBy { get; set; } = null!;

        public List<string> GetSuppliers() =>
            JsonSerializer.Deserialize<List<string>>(SuppliersJson) ?? new List<string>();

        public void SetSuppliers(List<string> suppliers) =>
            SuppliersJson = JsonSerializer.Serialize(suppliers);

        public List<string> GetManufacturers() =>
            JsonSerializer.Deserialize<List<string>>(ManufacturersJson) ?? new List<string>();

        public void SetManufacturers(List<string> manufacturers) =>
            ManufacturersJson = JsonSerializer.Serialize(manufacturers);
    }
}
