namespace HotelOps.Domain.Common;

/// <summary>
/// Fiziksel olarak silinmeyen, sadece "silindi" diye işaretlenen entity'ler (Doküman Bölüm 42).
/// DbContext'teki global query filter sayesinde silinmiş kayıtlar sorgulara otomatik gelmez.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAt { get; set; }
}
