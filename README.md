# Railway

SDK per Railway Oriented Programming in .NET: un core senza dipendenze e moduli opzionali, un pacchetto ciascuno.

Design doc completo: `docs/DESIGN.md`.

## Struttura

- `src/Railway.Core` — `Result<T>`, `Maybe<T>`, `Ensure`/`Map`/`Bind`/`Tap`/`Match` (fail-fast)
- `src/Railway.Validation` — `Check.For(x)` con aggregazione di **tutti** gli errori
- `src/Railway.AspNetCore` — mapping verso `IResult`/`IActionResult` con ProblemDetails (RFC 7807)
- `src/Railway.Http` — l'inverso, per HttpClient: `await client.GetAsync(url).ReadResultAsync<Member>()`
- `src/Railway.Json` — `Result<T>` e `Maybe<T>` con System.Text.Json: `options.AddRailway()`
- `src/Railway.EntityFrameworkCore` — `FirstOrErrorAsync` e `SaveChangesResultAsync`
- `src/Railway.FluentValidation` — usa i validator di FluentValidation: `validator.ValidateToResult(model)`
- `src/Railway.Testing` — asserzioni per qualsiasi framework di test: `result.ShouldBeSuccess()`, `result.ShouldFailWith("codice")`
- `src/Railway.Analyzers` — avvisi in compilazione: `RW0001` Result ignorato, `RW0002` `Value` letto senza controllo
- `samples/Railway.Sample.WebApi` — Minimal API di esempio, porta l'esempio Email del video nel nuovo SDK
- `tests/` — xUnit, un progetto per modulo

Tutti i moduli hanno come target `net10.0`, tranne Railway.Analyzers: gli analyzer devono essere `netstandard2.0`.

## Build

Serve l'SDK .NET 10. La solution è nel formato `.slnx` (XML): si apre con Visual Studio 2022 17.13+ o Visual Studio 2026, Rider e VS Code (C# Dev Kit).

```bash
dotnet restore Railway.slnx
dotnet build Railway.slnx
dotnet test Railway.slnx
```

## Note importanti prima di usarlo

- Le versioni dei pacchetti NuGet in `tests/Directory.Build.props` (xunit, Microsoft.NET.Test.Sdk) sono indicative: `dotnet list package --outdated` per allinearle.
- **FluentAssertions non è incluso di proposito**: dalla v8 (gennaio 2025) richiede una licenza commerciale a pagamento per uso commerciale. I test usano `Assert` di xUnit. Alternative gratuite: Shouldly o AwesomeAssertions.
- La skill Claude Code di graphify non è versionata: `graphify install --project --platform windows` la rigenera.
