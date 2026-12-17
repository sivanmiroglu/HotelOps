namespace HotelOps.Domain.Enums;

public enum PaymentMethod { Cash = 1, CreditCard = 2, DebitCard = 3, BankTransfer = 4 }

/// <summary>Payment = tahsilat, Refund = iade. İkisi de pozitif tutarla saklanır.</summary>
public enum PaymentType { Payment = 1, Refund = 2 }

public enum ChargeCategory { Minibar = 1, Restaurant = 2, Laundry = 3, Spa = 4, Transfer = 5, Other = 99 }

public enum HousekeepingTaskType { CheckoutCleaning = 1, StayoverCleaning = 2, Inspection = 3, Maintenance = 4 }

public enum MaintenanceStatus { Open = 1, InProgress = 2, Resolved = 3, Cancelled = 4 }
