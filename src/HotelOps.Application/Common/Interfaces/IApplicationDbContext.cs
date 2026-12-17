using HotelOps.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HotelOps.Application.Common.Interfaces;

/// <summary>
/// Application katmanının veritabanını gördüğü pencere.
/// Gerçek implementasyon (AppDbContext) Infrastructure'dadır; Application SQL Server'ı bilmez.
/// Ayrı bir Repository katmanı yazmıyoruz: DbSet zaten bir repository, DbContext zaten bir Unit of Work.
/// </summary>
public interface IApplicationDbContext
{
    DbSet<Hotel> Hotels { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
