namespace MerchantPanel.Accounts;

/// <summary>The payments API uses these same names.</summary>
public static class Roles
{
    /// <summary>Sees and filters payments.</summary>
    public const string Operator = "Operator";

    /// <summary>Also refunds them.</summary>
    public const string Admin = "Admin";
}
