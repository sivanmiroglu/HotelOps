namespace HotelOps.Domain.Common;

/// <summary>
/// Sistemdeki roller (Doküman Bölüm 4). Rol isimlerini string olarak her yere yazmak yerine
/// bu sabitleri kullanırız: [Authorize(Roles = Roles.Admin)] gibi. Yazım hatası derleme hatası olur.
/// </summary>
public static class Roles
{
    public const string Admin = nameof(Admin);
    public const string HotelManager = nameof(HotelManager);
    public const string Receptionist = nameof(Receptionist);
    public const string HousekeepingStaff = nameof(HousekeepingStaff);
    public const string MaintenanceStaff = nameof(MaintenanceStaff);

    public static readonly IReadOnlyList<string> All =
        [Admin, HotelManager, Receptionist, HousekeepingStaff, MaintenanceStaff];

    /// <summary>Rol kombinasyonları: [Authorize(Roles = Roles.Groups.Management)]</summary>
    public static class Groups
    {
        public const string Management = Admin + "," + HotelManager;
        public const string FrontOffice = Admin + "," + HotelManager + "," + Receptionist;
    }
}
