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
/tests
  Railway.Core.Tests/
  Railway.Validation.Tests/
  Railway.AspNetCore.Tests/
  Directory.Build.props      -> target e pacchetti xUnit condivisi
/samples
  Railway.Sample.WebApi/     -> Minimal API che usa tutti e 3 i moduli
Directory.Build.props        -> versioning, nullable enable, LangVersion condivisi
```

Un progetto = un pacchetto NuGet. Versionamento SemVer **indipendente per modulo** (Core può restare a v1.x stabile mentre AspNetCore itera più velocemente).

## 3. Target

- Tutti i moduli: solo `net10.0`.
- `Result<T>` come **readonly struct**: zero allocazioni heap nel percorso di successo.

## 4. Railway.Core — API surface

- `Error` (`record` estendibile: `Code`, `Message`, `Type`, `Field` opzionale) con factory `Failure`/`Validation`/`NotFound`/`Conflict`/`Unauthorized`/`Forbidden`/`Unexpected`. Si deriva per aggiungere dati: `record InsufficientFunds(decimal Missing) : Error(...)`. Alloca solo sul fallimento.
- `Result<T>`: `IsSuccess`, `IsFailure`, `Value` (lancia se fallito), `Error` (lancia se riuscito), `Success`, `Failure`, conversioni implicite da `T` e da `Error`. `Result.Success(x)`/`Result.Failure<T>(error)` con tipo inferito, anche per le interfacce.
- Operatori: `Ensure` (fail-fast), `Map`, `Bind`, `Tap`, `TapError`, `MapError`, `Match`, più le versioni `…Async`: da `Result<T>` con funzione asincrona, da `Task<Result<T>>` con funzione sincrona o asincrona. `Tap`/`TapError` con lambda async non compilano. `Ensure` accetta anche `Func<T, Error>`, valutata solo se serve.
- `Result.Try`/`TryAsync`: eccezione → `ExceptionError` (tipo `Unexpected`, conserva l'eccezione). `OperationCanceledException` non viene catturata.
- `Result<T>` e `Maybe<T>` sono `record struct`: `==` senza allocazioni e `ToString` leggibile.
- `Maybe<T>` (`Some`/`None`/`FromNullable`) con `ToResult(Error)`, `Map`, `Bind`, `Where`, `Match`, `GetValueOrDefault`, `Or`. `Maybe.FromNullable(x)` accetta anche `int?`. `Some(null)` lancia; `Map` che ritorna null dà `None`.
- `Unit` per i `Result` senza valore.

## 5. Railway.Validation — aggregazione errori

- `Validator<T>`: builder che porta sempre con sé il valore originale; `EnsureAll` valuta ogni regola e accumula gli errori, `EnsureOrStop` salta le regole successive se fallisce (precondizioni, es. non-null), `Build()` produce il `ValidationResult<T>`.
- `Validator.For(x)`: factory non generica per l'inferenza del tipo.
- `ValidationResult<T>`: `Value` o `Errors` (lista completa, mai vuota); `Map`, `ToResult` (verso fail-fast, primo errore).
- `ValidationResult.Combine(email, name).Map((e, n) => new Member(e, n))`: fino a 4 valori di tipo diverso, unendo tutti gli errori.

## 6. Railway.AspNetCore — integrazione

- `ToHttpResult()` per Minimal API, `ToActionResult(controller)` per MVC.
- Mapping `ErrorType` → status: `Failure`→422, `Validation`→400, `Unauthorized`→401, `Forbidden`→403, `NotFound`→404, `Conflict`→409, `Unexpected`→500. `Result<Unit>` riuscito→204.
- Fallimenti in formato **ProblemDetails (RFC 7807)**, con il codice nel campo `code`. `Unexpected` non espone il messaggio: per i log si usa `TapError`.
- `ValidationResult`: se c'è un errore non di validazione risponde con il primo di questi, altrimenti `ValidationProblem` con tutti gli errori per `Field` (o `Code` se manca).
- Risposte diverse da queste: `Match`.

## 7. Testing

xUnit con `Assert` nativo (FluentAssertions v8+ è a pagamento per uso commerciale). Test paralleli fail-fast vs aggregazione sullo stesso scenario, per documentare la differenza di comportamento.

## 8. Moduli futuri

- `Railway.MediatR` — pipeline behavior per request che ritornano `Result<T>`
- `Railway.FluentValidation` — bridge verso `ValidationResult<T>`
- `Railway.SourceGenerators` — `Ensure` generati da attributi sui value object
