namespace KSeF.Backend.Models.Constants;

public static class KSeFConstants
{
    public static class DateType
    {
        public const string PermanentStorage = "PermanentStorage";
        public const string Issue = "Issue";
        public const string Invoicing = "Invoicing";
    }

    public static class SubjectType
    {
        public const string Subject1 = "Subject1";
        public const string Subject2 = "Subject2";
    }

    public static class Direction
    {
        public const string Issued = "issued";
        public const string Received = "received";
    }

    public static class Environments
    {
        public const string Test = "Test";
        public const string Production = "Production";

        public static bool IsSupported(string? environment) => environment is Test or Production;
    }
}
