namespace Railway.Core;

/// <summary>
/// Rappresenta l'assenza di un valore di ritorno significativo — l'equivalente di
/// <see langword="void"/> per il pattern Railway, necessario perché <c>void</c> non può
/// essere usato come argomento generico (es. <c>Result&lt;Unit&gt;</c>).
/// </summary>
public readonly struct Unit : IEquatable<Unit>
{
    public static readonly Unit Value = default;

    public bool Equals(Unit other) => true;
    public override bool Equals(object? obj) => obj is Unit;
    public override int GetHashCode() => 0;
    public override string ToString() => "()";
}
