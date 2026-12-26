using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace FuzzyTurtle.Finance.Primitives;

/// <summary>Identifies a monetary denomination by its permanent canonical code.</summary>
public sealed class Currency : IEquatable<Currency>
{
    private Currency(string code)
    {
        Code = code;
    }

    /// <summary>Gets the canonical, case-sensitive identifier.</summary>
    public string Code
    {
        get;
    }

    /// <summary>Gets the Australian dollar.</summary>
    public static Currency AUD { get; } = new(nameof(AUD));

    /// <summary>Gets Bitcoin.</summary>
    public static Currency BTC { get; } = new(nameof(BTC));

    /// <summary>Gets the Canadian dollar.</summary>
    public static Currency CAD { get; } = new(nameof(CAD));

    /// <summary>Gets the Swiss franc.</summary>
    public static Currency CHF { get; } = new(nameof(CHF));

    /// <summary>Gets the Deutsche Mark.</summary>
    public static Currency DEM { get; } = new(nameof(DEM));

    /// <summary>Gets Ether.</summary>
    public static Currency ETH { get; } = new(nameof(ETH));

    /// <summary>Gets the euro.</summary>
    public static Currency EUR { get; } = new(nameof(EUR));

    /// <summary>Gets the British pound sterling.</summary>
    public static Currency GBP { get; } = new(nameof(GBP));

    /// <summary>Gets the Japanese yen.</summary>
    public static Currency JPY { get; } = new(nameof(JPY));

    /// <summary>Gets the Norwegian krone.</summary>
    public static Currency NOK { get; } = new(nameof(NOK));

    /// <summary>Gets the New Zealand dollar.</summary>
    public static Currency NZD { get; } = new(nameof(NZD));

    /// <summary>Gets the Swedish krona.</summary>
    public static Currency SEK { get; } = new(nameof(SEK));

    /// <summary>Gets the United States dollar.</summary>
    public static Currency USD { get; } = new(nameof(USD));

    /// <summary>Gets USD Coin.</summary>
    public static Currency USDC { get; } = new(nameof(USDC));

    /// <summary>Gets Tether USD.</summary>
    public static Currency USDT { get; } = new(nameof(USDT));

    /// <summary>Gets one troy ounce of silver.</summary>
    public static Currency XAG { get; } = new(nameof(XAG));

    /// <summary>Gets one troy ounce of gold.</summary>
    public static Currency XAU { get; } = new(nameof(XAU));

    /// <summary>Gets all recognized currencies in ascending ordinal code order.</summary>
    public static IReadOnlyList<Currency> All
    {
        get;
    } = Array.AsReadOnly<Currency>(
        [AUD, BTC, CAD, CHF, DEM, ETH, EUR, GBP, JPY, NOK, NZD, SEK, USD, USDC, USDT, XAG, XAU]);

    private static readonly FrozenDictionary<string, Currency> ByCode =
        All.ToFrozenDictionary(currency => currency.Code, StringComparer.Ordinal);

    /// <summary>Resolves an exact canonical code to its shared instance.</summary>
    /// <exception cref="ArgumentNullException">The input is null.</exception>
    /// <exception cref="FormatException">The code is unrecognized.</exception>
    public static Currency Parse(string input)
    {
        ArgumentNullException.ThrowIfNull(input);

        return TryParse(input, out Currency? currency)
            ? currency
            : throw new FormatException("Expected a recognized canonical currency code.");
    }

    /// <summary>Resolves an exact canonical code or returns false with a null result.</summary>
    public static bool TryParse(string? input, [NotNullWhen(true)] out Currency? currency)
    {
        currency = null;
        return input is not null && ByCode.TryGetValue(input, out currency);
    }

    /// <inheritdoc/>
    public bool Equals(Currency? other)
    {
        return string.Equals(Code, other?.Code, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return obj is Currency other && Equals(other);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(Code);
    }

    /// <summary>Compares canonical identities, treating two null references as equal.</summary>
    public static bool operator ==(Currency? left, Currency? right)
    {
        return Equals(left, right);
    }

    /// <summary>Determines whether two currency identities differ.</summary>
    public static bool operator !=(Currency? left, Currency? right)
    {
        return !Equals(left, right);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return Code;
    }
}
