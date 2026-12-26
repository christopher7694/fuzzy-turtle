namespace FuzzyTurtle.Finance.Primitives;

/// <summary>A signed decimal amount denominated in one currency.</summary>
/// <remarks>
/// Equality includes the currency even at zero. Arithmetic follows decimal precision,
/// overflow and division rules without rounding to a currency's minor unit.
/// Mixed currencies cause an <see cref="InvalidOperationException"/> for addition,
/// subtraction, ratios and ordering. Null operands are rejected except for equality.
/// </remarks>
public sealed record Money
{
    /// <summary>Creates an amount without quantizing it.</summary>
    /// <exception cref="ArgumentNullException">The currency is missing.</exception>
    public Money(decimal amount, Currency currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        Amount = amount;
        Currency = currency;
    }

    /// <summary>Gets the signed amount, including any fractional minor units.</summary>
    public decimal Amount
    {
        get;
    }

    /// <summary>Gets the denomination of the amount.</summary>
    public Currency Currency
    {
        get;
    }

    /// <summary>Returns the original amount.</summary>
    public static Money operator +(Money value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }

    /// <summary>Reverses the sign of the amount.</summary>
    public static Money operator -(Money value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Money(-value.Amount, value.Currency);
    }

    /// <summary>Adds two amounts in the same currency.</summary>
    public static Money operator +(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    /// <summary>Subtracts two amounts in the same currency.</summary>
    public static Money operator -(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return new Money(left.Amount - right.Amount, left.Currency);
    }

    /// <summary>Scales a monetary amount by a dimensionless factor.</summary>
    public static Money operator *(Money value, decimal factor)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Money(value.Amount * factor, value.Currency);
    }

    /// <summary>Scales a monetary amount by a dimensionless factor.</summary>
    public static Money operator *(decimal factor, Money value)
    {
        return value * factor;
    }

    /// <summary>Divides an amount by a scalar without allocating any remainder.</summary>
    public static Money operator /(Money value, decimal divisor)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new Money(value.Amount / divisor, value.Currency);
    }

    /// <summary>Returns the dimensionless ratio of two amounts in the same currency.</summary>
    public static decimal operator /(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return left.Amount / right.Amount;
    }

    /// <summary>Tests whether the first amount is less than the second in the same currency.</summary>
    public static bool operator <(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return left.Amount < right.Amount;
    }

    /// <summary>Tests whether the first amount is greater than the second in the same currency.</summary>
    public static bool operator >(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return left.Amount > right.Amount;
    }

    /// <summary>Tests whether the first amount is at most the second in the same currency.</summary>
    public static bool operator <=(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return left.Amount <= right.Amount;
    }

    /// <summary>Tests whether the first amount is at least the second in the same currency.</summary>
    public static bool operator >=(Money left, Money right)
    {
        RequireSameCurrency(left, right);
        return left.Amount >= right.Amount;
    }

    /// <summary>Returns the invariant decimal amount followed by the currency code.</summary>
    public override string ToString()
    {
        return FormattableString.Invariant($"{Amount} {Currency.Code}");
    }

    private static void RequireSameCurrency(Money left, Money right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (left.Currency != right.Currency)
        {
            throw new InvalidOperationException(
                $"Expected matching currencies, received {left.Currency.Code} and {right.Currency.Code}.");
        }
    }
}
