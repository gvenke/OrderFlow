namespace OrderFlow.SharedContracts.Constants
{
    public static class Constants
    {
        public const string Saga = "payment-saga";
        public const string Payments = "payments";
    }

    public enum PaymentStatus
    {
        Pending,
        Authorized,
        Captured,
        Rejected,
        Refunded
    }
}