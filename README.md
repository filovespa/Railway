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

## Esempi d'uso

### Result fail-fast

`Ensure`, `Map`, `Bind` e `Tap` si interrompono al primo errore. L'esito finale può essere letto con `Match`.

```csharp
using Railway.Core;

Result<Member> result = Result.Success("Ada Lovelace")
    .Ensure(name => !string.IsNullOrWhiteSpace(name),
        Error.Validation("Name.Empty", "Il nome è obbligatorio", "name"))
    .Map(name => name.Trim())
    .Bind(CreateMember)
    .Tap(member => Console.WriteLine($"Creato: {member.Name}"));

string response = result.Match(
    member => $"Benvenuto, {member.Name}",
    error => $"{error.Code}: {error.Message}");

static Result<Member> CreateMember(string name) =>
    Result.Success(new Member(name));
```

Le eccezioni possono essere convertite in `Result<T>` senza blocchi `try/catch`:

```csharp
Result<string> content = Result.Try(() => File.ReadAllText("config.json"));

Result<string> loaded = await Result.TryAsync(
    () => File.ReadAllTextAsync("config.json"));
```

### Validazione con tutti gli errori

`EnsureOrStop` è una precondizione che ferma le regole successive; `EnsureAll` valuta tutte le regole e accumula i fallimenti.

```csharp
using Railway.Core;
using Railway.Validation;

ValidationResult<Email> email = Check.For(input)
    .EnsureOrStop(
        value => !string.IsNullOrWhiteSpace(value),
        Error.Validation("Email.Empty", "L'email è obbligatoria", "email"))
    .EnsureAll(
        value => value.Length <= 255,
        Error.Validation("Email.TooLong", "L'email è troppo lunga", "email"))
    .EnsureAll(
        value => value.Contains('@'),
        Error.Validation("Email.Format", "Formato email non valido", "email"))
    .Build()
    .Map(value => new Email(value));
```

Più campi indipendenti possono essere combinati:

```csharp
ValidationResult<(Email Email, string Name)> member =
    Check.Combine(email, name);
```

### Minimal API

Un `ValidationResult<T>` o `Result<T>` può essere mappato direttamente nella risposta HTTP.

```csharp
using Railway.AspNetCore;

app.MapPost("/members", (RegisterMemberRequest request) =>
    Email.CreateWithAllErrors(request.Email).ToHttpResult());
```

### Maybe

Usa `Maybe<T>` quando l'assenza è normale e convertila in `Result<T>` nel punto in cui deve diventare un errore.

```csharp
using Railway.Core;

Maybe<Member> found = Maybe.FromNullable(member);

Result<Member> required = found.ToResult(
    Error.NotFound("Member.NotFound", "Membro non trovato"));
```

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
