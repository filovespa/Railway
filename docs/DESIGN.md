# Railway SDK — Design Document

> Nome di lavoro: **Railway**. Namespace root: `Railway.*`.

## 1. Visione

Un SDK per Railway Oriented Programming che va oltre l'esempio base (fail-fast su singola validazione) e copre due scenari reali:

- **Fail-fast**: la prima regola che fallisce interrompe la catena (es. business logic sequenziale, precondizioni).
- **Aggregazione errori**: tutte le regole vengono valutate e tutti gli errori raccolti (es. validazione form/API dove il client vuole l'elenco completo).

Adattabile a qualsiasi applicazione = core senza dipendenze, integrazioni come pacchetti opzionali separati.

## 2. Struttura della solution

```
Railway.slnx
/src
  Railway.Core/              -> Result<T>, Maybe<T>, Error, Ensure/Map/Bind/Tap/Match (fail-fast)
  Railway.Validation/        -> aggregazione multi-errore (Validator<T>), dipende da Railway.Core
  Railway.AspNetCore/        -> mapping Result -> IActionResult / IResult, ProblemDetails
  Railway.Http/              -> HttpResponseMessage -> Result/ValidationResult, l'inverso di AspNetCore
  Railway.Json/              -> converter System.Text.Json per Result e Maybe
  Railway.EntityFrameworkCore/ -> riga non trovata e salvataggio concorrente come Result
  Railway.FluentValidation/  -> validator di FluentValidation -> ValidationResult
  Railway.Testing/           -> asserzioni senza dipendenze da un framework di test
  Railway.Analyzers/         -> regole Roslyn RW0001 e RW0002, solo in compilazione
/tests
  Railway.<Modulo>.Tests/    -> uno per modulo
  Directory.Build.props      -> target e pacchetti xUnit condivisi
/samples
  Railway.Sample.WebApi/     -> Minimal API che usa Core, Validation e AspNetCore
Directory.Build.props        -> versioning, nullable, avvisi come errori
```

Un progetto = un pacchetto NuGet. Versionamento SemVer con **una sola versione per tutti i pacchetti** (in `Directory.Build.props`): i moduli dipendono l'uno dall'altro e così non si mescolano versioni incompatibili.

## 3. Target

- Tutti i moduli: solo `net10.0`. Unica eccezione Railway.Analyzers, `netstandard2.0`: Visual Studio carica gli analyzer in .NET Framework.
- `Result<T>` come **readonly struct**: zero allocazioni heap nel percorso di successo.

## 4. Railway.Core — API surface

- `Error` (`record` estendibile: `Code`, `Message`, `Type`, `Field` opzionale) con factory `Failure`/`Validation`/`NotFound`/`Conflict`/`Unauthorized`/`Forbidden`/`Unexpected`. Si deriva per aggiungere dati: `record InsufficientFunds(decimal Missing) : Error(...)`. Alloca solo sul fallimento.
- `Result<T>`: `IsSuccess`, `IsFailure`, `Value` (lancia se fallito), `Error` (lancia se riuscito), `Success`, `Failure`, conversioni implicite da `T` e da `Error`. `Result.Success(x)`/`Result.Failure<T>(error)` con tipo inferito, anche per le interfacce.
- Operatori: `Ensure` (fail-fast), `Map`, `Bind`, `Tap`, `TapError`, `MapError`, `Match`, più le versioni `…Async`: da `Result<T>` con funzione asincrona, da `Task<Result<T>>` con funzione sincrona o asincrona. `Tap`/`TapError` con lambda async non compilano. Dopo un `await` le funzioni passate restano nel contesto di chi chiama (es. thread UI). `Ensure` accetta anche `Func<T, Error>`, valutata solo se serve.
- `Result.Try`/`TryAsync`: eccezione → `ExceptionError` (tipo `Unexpected`, conserva l'eccezione). Un annullamento non viene catturato, un timeout (anche di `HttpClient`) sì.
- `Result<T>` e `Maybe<T>` sono `record struct`: `==` senza allocazioni e `ToString` leggibile.
- `Maybe<T>` (`Some`/`None`/`FromNullable`) con `ToResult(Error)`, `Map`, `Bind`, `Where`, `Match`, `GetValueOrDefault`, `Or`. `Maybe.FromNullable(x)` accetta anche `int?`. `Some(null)` lancia; `Map` che ritorna null dà `None`.
- `Unit` per i `Result` senza valore.

## 5. Railway.Validation — aggregazione errori

- `Validator<T>`: builder che porta sempre con sé il valore originale; `EnsureAll` valuta ogni regola e accumula gli errori, `EnsureOrStop` salta le regole successive se fallisce (precondizioni, es. non-null), `Build()` produce il `ValidationResult<T>`.
- `Check.For(x)`: punto di ingresso, apre un `Validator<T>`. Il nome evita il conflitto con `System.ComponentModel.DataAnnotations`.
- `ValidationResult<T>`: `Value` o `Errors` (lista completa, mai vuota); `Map`, `ToResult` (verso fail-fast, primo errore).
- `Check.Combine(email, name).Map((e, n) => new Member(e, n))`: fino a 4 valori di tipo diverso, unendo tutti gli errori.

## 6. Railway.AspNetCore — integrazione

- `ToHttpResult()` per Minimal API, `ToActionResult(controller)` per MVC.
- Mapping `ErrorType` → status: `Failure`→422, `Validation`→400, `Unauthorized`→401, `Forbidden`→403, `NotFound`→404, `Conflict`→409, `Unexpected`→500. `Result<Unit>` riuscito→204.
- Fallimenti in formato **ProblemDetails (RFC 7807)**, con `code` e, se presente, `field`. `Unexpected` non espone il messaggio: per i log si usa `TapError`.
- `ValidationResult`: se c'è un errore non di validazione risponde con il primo di questi, altrimenti `ValidationProblem` con tutti gli errori per `Field` (o `Code` se manca).
- Risposte diverse da queste: `Match`.

## 7. Moduli di integrazione

- **Railway.Http**: `ReadResultAsync<T>` e `ReadValidationResultAsync<T>` su `Task<HttpResponseMessage>`. Codice, campo e tipo arrivano da ProblemDetails; senza, l'errore è `Http.<status>`. Rete, timeout e JSON non valido diventano `ExceptionError`.
- **Railway.Json**: `AddRailway()` sulle `JsonSerializerOptions`. Di un errore derivato si scrivono solo codice, messaggio, tipo e campo. `Maybe` è il valore nudo o `null`.
- **Railway.EntityFrameworkCore**: `FirstOrErrorAsync(error)`; `SaveChangesResultAsync()` dà `Conflict` con codice `Db.Concurrency` se la riga è cambiata nel frattempo.
- **Railway.FluentValidation**: `ValidateToResult`/`ValidateToResultAsync`, `ToValidationResult` per un esito già calcolato. Le eccezioni nelle regole si propagano, come in `Check.For`.
- **Railway.Testing**: `ShouldBeSuccess`, `ShouldFail`, `ShouldFailWith`, `ShouldBe<TError>`, `ShouldBeSome`, `ShouldBeNone`.
- **Railway.Analyzers**: `RW0001` (avviso) per un Result ignorato, si scarta in modo esplicito con `_ =`; `RW0002` (informazione) per un `Value` letto senza nessun controllo nello stesso membro. `_ =` serve anche per `Received()` di NSubstitute. Non vede un `Task<Result<T>>` restituito come `Task`, né i risultati persi in `Task.WhenAll`.

## 8. Testing

xUnit con `Assert` nativo (FluentAssertions v8+ è a pagamento per uso commerciale). Test paralleli fail-fast vs aggregazione sullo stesso scenario, per documentare la differenza di comportamento.
