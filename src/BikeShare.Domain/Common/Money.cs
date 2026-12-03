namespace BikeShare.Domain.Common;

public sealed class Money : IEquatable<Money>
{
    public decimal Amount { get; }
    public string Currency { get; }

    public Money(decimal amount, string currency = "CZK")
    {
        if (amount < 0)
            throw new DomainValidationException("Peněžní částka nesmí být záporná.");
        if (string.IsNullOrWhiteSpace(currency))
            throw new DomainValidationException("Měna musí být vyplněna.");

        Amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        Currency = currency.Trim().ToUpperInvariant();
    }

    public static Money Zero(string currency = "CZK") => new(0m, currency);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Multiply(decimal factor)
    {
        if (factor < 0)
            throw new DomainValidationException("Násobitel ceny nesmí být záporný.");
        return new Money(Amount * factor, Currency);
    }

    public Money ApplyPercentageDiscount(decimal discountPercent)
    {
        if (discountPercent < 0 || discountPercent > 100)
            throw new DomainValidationException("Sleva musí být v intervalu 0 až 100 %.");
        var factor = (100m - discountPercent) / 100m;
        return new Money(Amount * factor, Currency);
    }

    private void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.OrdinalIgnoreCase))
            throw new DomainValidationException($"Nelze kombinovat různé měny ({Currency} a {other.Currency}).");
    }

    public bool Equals(Money? other) =>
        other is not null && Amount == other.Amount && Currency == other.Currency;

    public override bool Equals(object? obj) => Equals(obj as Money);
    public override int GetHashCode() => HashCode.Combine(Amount, Currency);
    public override string ToString() => $"{Amount:0.00} {Currency}";
}
