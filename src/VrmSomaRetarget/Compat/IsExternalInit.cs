// Polyfills for the netstandard2.1 target. The net10.0 target uses the framework types instead.

#if NETSTANDARD2_1
namespace System.Runtime.CompilerServices;

/// <summary>Enables <c>init</c> accessors and positional records on netstandard2.1.</summary>
internal static class IsExternalInit
{
}
#endif
