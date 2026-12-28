namespace MerchantPanel.Payments;

public enum PaymentStatus
{
    Pending,
    Approved,
    Declined,
    Failed,
    RefundPending,
    Refunded,
}

public enum AttemptStatus
{
    Started,
    Approved,
    Declined,
    NotCharged,
    Unknown,
}

public record Attempt(string Processor, AttemptStatus Status, string? ChargeId, string? Detail);

/// <param name="AmountMinor">In cents.</param>
public record Payment(
    Guid Id, PaymentStatus Status, long AmountMinor, string Currency, DateTimeOffset CreatedAt, string? RefundId,
    Attempt[] Attempts)
{
    public string? ChargedBy => Attempts.SingleOrDefault(a => a.Status == AttemptStatus.Approved)?.Processor;
}

public record PaymentPage(Payment[] Items, int Page, int Pages, int Total);

/// <param name="To">Included.</param>
public record PaymentFilter(PaymentStatus? Status, DateOnly? From, DateOnly? To)
{
    public bool IsEmpty => this is (null, null, null);
}
