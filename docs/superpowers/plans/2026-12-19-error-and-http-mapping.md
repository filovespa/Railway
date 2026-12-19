# Error estendibile e mapping HTTP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Permettere errori tipizzati definiti da chi usa la libreria e dare risposte HTTP corrette senza configurazione.

**Architecture:** `Error` passa da struct a `record` non sealed. `Result` e `ValidationResult` restano struct e traducono il null di `default` in `Error.None`. Minimal API e MVC condividono le stesse regole.

**Tech Stack:** .NET 10, ASP.NET Core, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-19-error-and-http-mapping-design.md`

## Global Constraints

- Solo `net10.0`, nessuna nuova dipendenza.
- Status: `Failure` 422, `Validation` 400, `Unauthorized` 401, `Forbidden` 403, `NotFound` 404, `Conflict` 409, `Unexpected` 500.

## Review Focus

- Errore derivato attraverso una catena: il tipo originale si conserva (Task 1).
- `Failure(null)` o lista con un null: eccezione subito, non più avanti (Task 1).
- `default(Result<T>)`: `Error.None`, risposta 500 (Task 1 e 2).
- `Unexpected`: il messaggio non compare né in Minimal API né in MVC (Task 2).
- Errori con e senza `Field` insieme: nessuno si perde (Task 2).

### Task 1: Error estendibile

**Files:** `src/Railway.Core/Error.cs`, `ErrorType.cs`, `Result.cs`, `src/Railway.Validation/ValidationResult.cs`; test in `ResultTests.cs`, `ValidatorTests.cs`.

**Interfaces:** Produces: `record Error(string Code, string Message, ErrorType Type = ErrorType.Failure, string? Field = null)`, `Error.Validation(string code, string message, string? field = null)`, `Error.Forbidden(string code, string message)`, `ErrorType.Forbidden = 6`.

- [x] Test: `CustomError_KeepsItsTypeThroughTheChain`, `Failure_RejectsNullError`, `Failure_RejectsNullItems`, `DefaultResult_IsFailureWithErrorNone`
- [x] Implementare, build e test verdi, commit

### Task 2: Mapping HTTP

**Files:** `src/Railway.AspNetCore/ResultHttpExtensions.cs`, `samples/Railway.Sample.WebApi/Member.cs`, `docs/DESIGN.md`, `README.md`; test in `ResultHttpExtensionsTests.cs`.

**Interfaces:** Consumes: `Error.Field`, `ErrorType.Forbidden`. Le firme pubbliche di `ToHttpResult` e `ToActionResult` non cambiano.

- [x] Test, per Minimal API e MVC: ogni `ErrorType` allo status della tabella; `code` nelle extensions e titolo standard; `Unexpected` senza messaggio; `Unit` 204; `Conflict` in un `ValidationResult` 409; chiavi `Field` e `Code`; `default` 500
- [x] Implementare, aggiornare sample e documentazione, test verdi, commit
