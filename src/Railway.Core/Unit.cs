namespace Railway.Core;

/// <summary>
/// Rappresenta l'assenza di un valore di ritorno significativo — l'equivalente di
/// <see langword="void"/> per il pattern Railway, necessario perché <c>void</c> non può
/// essere usato come argomento generico (es. <c>Result&lt;Unit&gt;</c>).
/// </summary>
public readonly record struct Unit
{
    public static readonly Unit Value = default;

    public override string ToString() => "()";
}
