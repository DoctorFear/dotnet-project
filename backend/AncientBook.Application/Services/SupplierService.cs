using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AncientBook.Application.DTOs;
using AncientBook.Application.Interfaces;
using AncientBook.Domain.Common;
using AncientBook.Domain.Entities;

namespace AncientBook.Application.Services
{
    public interface ISupplierService
    {
        Task<List<SupplierDto>> GetAllSuppliersAsync(string? searchKeyword = null, string? status = null);
        Task<SupplierDto?> GetSupplierByIdAsync(int id);
        Task<SupplierDto> CreateSupplierAsync(CreateSupplierDto dto, string? createdBy = null, int? actorUserId = null);
        Task<bool> UpdateSupplierAsync(int id, UpdateSupplierDto dto, string? updatedBy = null, int? actorUserId = null);
        Task<bool> UpdateSupplierStatusAsync(int id, string status, string? updatedBy = null, int? actorUserId = null);
    }

    public class SupplierService : ISupplierService
    {
        private readonly ISupplierRepository _supplierRepository;
        private readonly IAuditLogRepository _auditLogRepository;

        public SupplierService(ISupplierRepository supplierRepository, IAuditLogRepository auditLogRepository)
        {
            _supplierRepository = supplierRepository;
            _auditLogRepository = auditLogRepository;
        }

        public async Task<List<SupplierDto>> GetAllSuppliersAsync(string? searchKeyword = null, string? status = null)
        {
            var suppliers = await _supplierRepository.GetAllAsync(searchKeyword, status);
            return suppliers.Select(MapToDto).ToList();
        }

        public async Task<SupplierDto?> GetSupplierByIdAsync(int id)
        {
            var supplier = await _supplierRepository.GetByIdAsync(id);
            return supplier == null ? null : MapToDto(supplier);
        }

        public async Task<SupplierDto> CreateSupplierAsync(CreateSupplierDto dto, string? createdBy = null, int? actorUserId = null)
        {
            ValidateSupplierFields(dto.Name, dto.TaxCode, dto.Phone, dto.Email);

            var existing = await _supplierRepository.GetByTaxCodeAsync(dto.TaxCode.Trim());
            if (existing != null)
            {
                throw new InvalidOperationException($"Mã số thuế '{dto.TaxCode.Trim()}' đã tồn tại trên hệ thống.");
            }

            var supplier = new Supplier
            {
                Name = dto.Name.Trim(),
                TaxCode = dto.TaxCode.Trim(),
                Address = dto.Address?.Trim() ?? string.Empty,
                Phone = dto.Phone?.Trim() ?? string.Empty,
                Email = dto.Email?.Trim() ?? string.Empty,
                ContactPerson = dto.ContactPerson?.Trim() ?? string.Empty,
                Status = "Active",
                CreatedBy = createdBy
            };

            await _supplierRepository.AddAsync(supplier);
            await _supplierRepository.SaveChangesAsync();

            await _auditLogRepository.AddAsync(new AuditLog
            {
                UserId = actorUserId,
                Action = "SupplierCreated",
                Module = "INVENTORY",
                EntityName = "Supplier",
                RecordId = supplier.Id.ToString(),
                OldValues = null,
                NewValues = JsonSerializer.Serialize(new { supplier.Name, supplier.TaxCode, supplier.Phone, supplier.Email, supplier.Status }),
                Details = $"Thêm mới nhà cung cấp '{supplier.Name}' (MST: {supplier.TaxCode}).",
                Timestamp = TimeZoneHelper.GetVietnamTime()
            });
            await _supplierRepository.SaveChangesAsync();

            return MapToDto(supplier);
        }

        public async Task<bool> UpdateSupplierAsync(int id, UpdateSupplierDto dto, string? updatedBy = null, int? actorUserId = null)
        {
            var supplier = await _supplierRepository.GetByIdAsync(id);
            if (supplier == null) return false;

            ValidateSupplierFields(dto.Name, dto.TaxCode, dto.Phone, dto.Email);

            var newTaxCode = dto.TaxCode.Trim();
            if (!string.Equals(supplier.TaxCode, newTaxCode, StringComparison.OrdinalIgnoreCase))
            {
                var existing = await _supplierRepository.GetByTaxCodeAsync(newTaxCode);
                if (existing != null && existing.Id != id)
                {
                    throw new InvalidOperationException($"Mã số thuế '{newTaxCode}' đã được sử dụng bởi nhà cung cấp khác.");
                }
            }

            var oldSnapshot = new
            {
                supplier.Name,
                supplier.TaxCode,
                supplier.Phone,
                supplier.Email,
                supplier.ContactPerson,
                supplier.Address,
                supplier.Status
            };

            supplier.Name = dto.Name.Trim();
            supplier.TaxCode = newTaxCode;
            supplier.Address = dto.Address?.Trim() ?? string.Empty;
            supplier.Phone = dto.Phone?.Trim() ?? string.Empty;
            supplier.Email = dto.Email?.Trim() ?? string.Empty;
            supplier.ContactPerson = dto.ContactPerson?.Trim() ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(dto.Status))
            {
                var normalizedStatus = NormalizeSupplierStatus(dto.Status);
                supplier.Status = normalizedStatus;
            }
            supplier.UpdatedBy = updatedBy;

            _supplierRepository.Update(supplier);

            await _auditLogRepository.AddAsync(new AuditLog
            {
                UserId = actorUserId,
                Action = "SupplierUpdated",
                Module = "INVENTORY",
                EntityName = "Supplier",
                RecordId = supplier.Id.ToString(),
                OldValues = JsonSerializer.Serialize(oldSnapshot),
                NewValues = JsonSerializer.Serialize(new
                {
                    supplier.Name,
                    supplier.TaxCode,
                    supplier.Phone,
                    supplier.Email,
                    supplier.ContactPerson,
                    supplier.Address,
                    supplier.Status
                }),
                Details = $"Cập nhật thông tin nhà cung cấp '{supplier.Name}' (MST: {supplier.TaxCode}).",
                Timestamp = TimeZoneHelper.GetVietnamTime()
            });

            await _supplierRepository.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateSupplierStatusAsync(int id, string status, string? updatedBy = null, int? actorUserId = null)
        {
            var supplier = await _supplierRepository.GetByIdAsync(id);
            if (supplier == null) return false;

            var normalizedStatus = NormalizeSupplierStatus(status);
            var oldStatus = supplier.Status;

            supplier.Status = normalizedStatus;
            supplier.UpdatedBy = updatedBy;

            _supplierRepository.Update(supplier);

            await _auditLogRepository.AddAsync(new AuditLog
            {
                UserId = actorUserId,
                Action = "SupplierStatusUpdated",
                Module = "INVENTORY",
                EntityName = "Supplier",
                RecordId = supplier.Id.ToString(),
                OldValues = JsonSerializer.Serialize(new { Status = oldStatus }),
                NewValues = JsonSerializer.Serialize(new { Status = normalizedStatus }),
                Details = $"Chuyển trạng thái hợp tác NCC '{supplier.Name}' từ {oldStatus} sang {normalizedStatus}.",
                Timestamp = TimeZoneHelper.GetVietnamTime()
            });

            await _supplierRepository.SaveChangesAsync();
            return true;
        }

        private static void ValidateSupplierFields(string? name, string? taxCode, string? phone, string? email)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Tên nhà cung cấp không được để trống.");
            }
            if (string.IsNullOrWhiteSpace(taxCode))
            {
                throw new InvalidOperationException("Mã số thuế nhà cung cấp không được để trống.");
            }
            if (!string.IsNullOrWhiteSpace(phone) && !Regex.IsMatch(phone.Trim(), @"^\d{8,15}$"))
            {
                throw new InvalidOperationException("Số điện thoại nhà cung cấp phải gồm từ 8 đến 15 chữ số.");
            }
            if (!string.IsNullOrWhiteSpace(email) && !Regex.IsMatch(email.Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
            {
                throw new InvalidOperationException("Email nhà cung cấp không đúng định dạng.");
            }
        }

        private static string NormalizeSupplierStatus(string? status)
        {
            if (string.Equals(status?.Trim(), "Active", StringComparison.OrdinalIgnoreCase)) return "Active";
            if (string.Equals(status?.Trim(), "Inactive", StringComparison.OrdinalIgnoreCase)) return "Inactive";
            throw new InvalidOperationException("Trạng thái hợp tác không hợp lệ (chỉ chấp nhận Active hoặc Inactive).");
        }

        private static SupplierDto MapToDto(Supplier s)
        {
            return new SupplierDto
            {
                Id = s.Id,
                Name = s.Name,
                TaxCode = s.TaxCode,
                Address = s.Address,
                Phone = s.Phone,
                Email = s.Email,
                ContactPerson = s.ContactPerson,
                Status = s.Status,
                CreatedAt = s.CreatedAt
            };
        }
    }
}
