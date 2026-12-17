namespace HotelOps.Domain.Common;

/// <summary>
/// Tüm entity'lerin ortak atası. Doküman Id tipi olarak long öneriyor.
/// </summary>
public abstract class BaseEntity
{
    public long Id { get; set; }
}
