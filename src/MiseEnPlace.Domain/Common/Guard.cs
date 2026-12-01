namespace MiseEnPlace.Domain.Common;

public static class Guard
{
    /// <summary>Exige texto no vacío y devuelve el valor sin espacios en los extremos.</summary>
    public static string AgainstNullOrWhiteSpace(string? value, string field, int maxLength, int minLength = 1)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainValidationException(field, $"El campo '{field}' es obligatorio.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length < minLength || trimmed.Length > maxLength)
        {
            throw new DomainValidationException(field,
                $"El campo '{field}' debe tener entre {minLength} y {maxLength} caracteres.");
        }

        return trimmed;
    }

    /// <summary>Texto opcional: vacío o solo espacios se normaliza a <c>null</c>.</summary>
    public static string? AgainstTooLong(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainValidationException(field,
                $"El campo '{field}' admite como máximo {maxLength} caracteres.");
        }

        return trimmed;
    }

    public static int AgainstOutOfRange(int value, int min, int max, string field)
    {
        if (value < min || value > max)
        {
            throw new DomainValidationException(field, $"El campo '{field}' debe estar entre {min} y {max}.");
        }

        return value;
    }

    public static decimal AgainstOutOfRange(decimal value, decimal min, decimal max, string field)
    {
        if (value < min || value > max)
        {
            throw new DomainValidationException(field, $"El campo '{field}' debe estar entre {min} y {max}.");
        }

        return value;
    }

    public static DateTimeOffset AgainstNonUtc(DateTimeOffset value, string field)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new DomainValidationException(field, $"El campo '{field}' debe expresarse en UTC.");
        }

        return value;
    }

    public static TEnum AgainstUndefinedEnum<TEnum>(TEnum value, string field)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainValidationException(field, $"El valor '{value}' no es válido para '{field}'.");
        }

        return value;
    }
}
