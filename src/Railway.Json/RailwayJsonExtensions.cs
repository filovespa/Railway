using System.Text.Json;
using Railway.Core;

namespace Railway.Json;

public static class RailwayJsonExtensions
{
    /// <summary>
    /// Registra i converter di <see cref="Result{T}"/> e <see cref="Maybe{T}"/> e ritorna le stesse opzioni.
    /// Un Maybe è il valore nudo, oppure <c>null</c> per None. Un Result è
    /// <c>{"isSuccess":true,"value":...}</c> oppure
    /// <c>{"isSuccess":false,"error":{"code":"...","message":"...","type":"Validation","field":"email"}}</c>:
    /// questi nomi sono fissi, mentre il valore segue le opzioni di chi chiama.
    /// Un JSON malformato lancia <see cref="JsonException"/>.
    /// </summary>
    /// <remarks>
    /// Degli errori derivati da <see cref="Error"/>, compreso <see cref="ExceptionError"/>, si scrivono solo
    /// codice, messaggio, tipo e campo: eccezione e dati aggiuntivi si perdono, e in lettura si ottiene un
    /// semplice <see cref="Error"/>.
    /// Il messaggio è scritto per intero anche per gli errori Unexpected, quindi può contenere dettagli interni:
    /// per le risposte HTTP usa ToHttpResult di Railway.AspNetCore.
    /// Un Maybe dentro un Maybe perde la differenza tra Some(None) e None. ReferenceHandler non segue i riferimenti
    /// attraverso Result e Maybe. Le opzioni Strict valgono per il valore, non per l'oggetto che lo contiene.
    /// </remarks>
    public static JsonSerializerOptions AddRailway(this JsonSerializerOptions options)
    {
        options.Converters.Add(new RailwayConverterFactory());
        return options;
    }
}
