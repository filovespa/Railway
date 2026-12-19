# Railway

SDK per Railway Oriented Programming in .NET — Result / Validation / ASP.NET Core come moduli indipendenti e pacchettizzabili.

Design doc completo: `docs/DESIGN.md`.

## Struttura

- `src/Railway.Core` — `Result<T>`, `Maybe<T>`, `Ensure`/`Map`/`Bind`/`Tap`/`Match` (fail-fast). Target: `netstandard2.1`, `net10.0`
- `src/Railway.Validation` — `Validator<T>` con aggregazione di **tutti** gli errori. Target: `netstandard2.1`, `net10.0`
- `src/Railway.AspNetCore` — mapping verso `IResult`/`IActionResult` con ProblemDetails (RFC 7807). Target: `net10.0`
- `samples/Railway.Sample.WebApi` — Minimal API di esempio, porta l'esempio Email del video nel nuovo SDK
- `tests/` — xUnit, un progetto per modulo

## Build

Serve l'SDK .NET 10. La solution è nel formato `.slnx` (XML): si apre con Visual Studio 2022 17.13+ o Visual Studio 2026, Rider e VS Code (C# Dev Kit).

```bash
dotnet restore Railway.slnx
dotnet build Railway.slnx
dotnet test Railway.slnx
```

## Note importanti prima di usarlo

- **Questo scaffold non è ancora stato compilato**: è stato scritto senza un SDK .NET a disposizione per verificarlo. Prima cosa da fare: build, e sistemare eventuali errori.
- Le versioni dei pacchetti NuGet nei `.csproj` di test (xunit, Microsoft.NET.Test.Sdk) sono indicative: `dotnet list package --outdated` per allinearle.
- **FluentAssertions non è incluso di proposito**: dalla v8 (gennaio 2025) richiede una licenza commerciale a pagamento per uso commerciale. I test usano `Assert` di xUnit. Alternative gratuite: Shouldly o AwesomeAssertions.
- `Railway.AspNetCore` punta solo a `net10.0` (non `netstandard2.1`) perché ASP.NET Core non supporta target netstandard dalla 3.0 in poi.
