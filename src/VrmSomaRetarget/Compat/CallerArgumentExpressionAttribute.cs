// Polyfill for the netstandard2.1 target. The net10.0 target uses the framework attribute instead.

#if NETSTANDARD2_1
namespace System.Runtime.CompilerServices;

/// <summary>Lets a guarded call site pass its own argument expression as the parameter name.</summary>
[AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false, Inherited = false)]
internal sealed class CallerArgumentExpressionAttribute : Attribute
{
    public CallerArgumentExpressionAttribute(string parameterName) => ParameterName = parameterName;

    public string ParameterName { get; }
}
#endif
