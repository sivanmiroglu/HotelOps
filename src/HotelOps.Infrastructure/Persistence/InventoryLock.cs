using HotelOps.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HotelOps.Infrastructure.Persistence;

/// <summary>
/// sp_getapplock: SQL Server'ın "isimli kilit" özelliği. Satır kilidi değil, bizim verdiğimiz isme
/// ("inventory:1:3" = otel 1, oda tipi 3) kilit koyar. LockOwner = Transaction → commit/rollback'te kendiliğinden bırakılır.
/// Farklı oda tiplerine rezervasyonlar birbirini beklemez; aynı tipe gelenler sıraya girer.
/// Uygulama birden fazla sunucuda çalışsa bile kilit veritabanında olduğu için doğru çalışır (lock(){} bunu yapamaz).
/// </summary>
public sealed class InventoryLock(AppDbContext db) : IInventoryLock
{
    public async Task<IInventoryLockHandle> AcquireAsync(long hotelId, IEnumerable<long> roomTypeIds, CancellationToken ct = default)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            foreach (var typeId in roomTypeIds.Distinct().Order())
            {
                var resource = $"inventory:{hotelId}:{typeId}";
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    DECLARE @result int;
                    EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
                    IF @result < 0 THROW 50001, 'Could not acquire inventory lock.', 1;
                    """, ct);
            }
            return new Handle(transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private sealed class Handle(IDbContextTransaction transaction) : IInventoryLockHandle
    {
        public Task CommitAsync(CancellationToken ct = default) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}

public sealed class DocumentNumberGenerator(AppDbContext db) : IDocumentNumberGenerator
{
    public const string ReservationSequence = "ReservationNumbers";
    public const string InvoiceSequence = "InvoiceNumbers";

    public async Task<string> NextAsync(DocumentSequence sequence, int year, CancellationToken ct = default)
    {
        var (name, prefix) = sequence switch
        {
            DocumentSequence.Reservation => (ReservationSequence, "RSV"),
            DocumentSequence.Invoice => (InvoiceSequence, "INV"),
            _ => throw new ArgumentOutOfRangeException(nameof(sequence)),
        };
        // SEQUENCE transaction rollback'inden etkilenmez: numara atlanabilir ama ASLA tekrar etmez.
        // ToListAsync: sorgu "compose" edilmez (NEXT VALUE FOR alt sorguda kullanılamaz).
        var next = (await db.Database.SqlQueryRaw<long>($"SELECT NEXT VALUE FOR dbo.{name} AS [Value]").ToListAsync(ct)).Single();
        return $"{prefix}-{year}-{next:D6}";
    }
}
