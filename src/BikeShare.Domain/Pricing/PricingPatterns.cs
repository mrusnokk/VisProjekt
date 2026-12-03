using BikeShare.Domain.Common;

namespace BikeShare.Domain.Pricing;

public interface IDiscountPolicy
{
    string Nazev { get; }
    int? SlevovaAkceId { get; }
    Money Apply(Money basePrice);
}

public sealed class NoDiscountPolicy : IDiscountPolicy
{
    public static readonly NoDiscountPolicy Instance = new();
    private NoDiscountPolicy() { }

    public string Nazev => "Bez slevy";
    public int? SlevovaAkceId => null;
    public Money Apply(Money basePrice) => basePrice;
}

public sealed class PercentageDiscountPolicy : IDiscountPolicy
{
    private readonly decimal _percent;

    public string Nazev { get; }
    public int? SlevovaAkceId { get; }

    public PercentageDiscountPolicy(int akceId, string nazev, decimal percent)
    {
        if (percent <= 0 || percent > 100)
            throw new DomainValidationException("Procentní sleva musí být v intervalu 1–100 %.");
        SlevovaAkceId = akceId;
        Nazev = $"{nazev} (-{percent:0.#} %)";
        _percent = percent;
    }

    public Money Apply(Money basePrice) => basePrice.ApplyPercentageDiscount(_percent);
}

public interface IPricingStrategy
{
    Money Calculate(int minutes, Money pricePerMinute, IDiscountPolicy discountPolicy);
}

public sealed class StandardPricingStrategy : IPricingStrategy
{
    public Money Calculate(int minutes, Money pricePerMinute, IDiscountPolicy discountPolicy)
    {
        if (minutes <= 0)
            throw new DomainValidationException("Délka výpůjčky musí být alespoň 1 minuta.");

        var basePrice = pricePerMinute.Multiply(minutes);
        return discountPolicy.Apply(basePrice);
    }
}
