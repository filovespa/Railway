#if !NET5_0_OR_GREATER
namespace System.Runtime.CompilerServices;

// Richiesto dal compilatore per init e record: netstandard2.1 non lo include.
internal static class IsExternalInit { }
#endif
