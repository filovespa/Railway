# Error estendibile e mapping HTTP

Approvato il 2026-12-19. Modifiche incompatibili, da fare prima della 1.0.

## Scopo

Chi usa la libreria deve poter creare i propri tipi di errore senza modificarla, e ottenere risposte HTTP corrette senza configurazione.

## Approcci considerati per `Error`

- **A. `record` estendibile (scelto).** Errori tipizzati riconoscibili con `switch`. Costo: un'allocazione sul fallimento.
- B. `sealed record` con dizionario di metadati. Dati non tipizzati, confronto tra errori inaffidabile.
- C. Struct con `Field`. Nessuna allocazione, ma `Result<T>` cresce e resta chiuso.

## Regole

- `Error` è un `record` non sealed: `Code`, `Message`, `Type`, `Field` opzionale.
- `default(Result<T>).Error` e `default(ValidationResult<T>).Errors` espongono ancora `Error.None`, mai null. `Failure(null)` lancia.
- `Error.None` ha tipo `Unexpected`: un risultato mai inizializzato è un bug del server e dà 500.
- Nuovo `ErrorType.Forbidden`.

| Caso | Risposta |
|---|---|
| `Failure` | 422 |
| `Validation` | 400 |
| `Unauthorized` | 401 |
| `Forbidden` | 403 |
| `NotFound` | 404 |
| `Conflict` | 409 |
| `Unexpected` | 500 senza il messaggio dell'errore; per i log si usa `TapError` |
| `Result<Unit>` o `ValidationResult<Unit>` riuscito | 204 |
| `ValidationResult` con errori non di validazione | Risposta del primo di questi |
| `ValidationResult` con soli errori di validazione | 400, `errors` con chiave `Field`, o `Code` se manca |

- `title` è quello standard dello status; il codice va nel campo `code`; `detail` è il messaggio.
- Stesse regole per Minimal API e MVC.

## Fuori ambito

Mapping configurabile (si usa `Match`), 201 Created, metadati OpenAPI, percorsi annidati per `Field`.
