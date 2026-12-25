using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace VrmSomaRetarget;

/// <summary>
/// Argument checks shared by the netstandard2.1 and net10.0 targets. They throw the same
/// exceptions, with the same parameter name, as the modern BCL helpers they replace.
/// </summary>
internal static class Guard
{
    public static void NotNull(
        [NotNull] object? value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }
    }

    public static void NotNullOrEmpty(
        [NotNull] string? value,
        [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value is null)
        {
            throw new ArgumentNullException(paramName);
        }

        if (value.Length == 0)
        {
            throw new ArgumentException("The value cannot be an empty string.", paramName);
        }
    }
}
