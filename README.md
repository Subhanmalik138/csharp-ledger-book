# LedgerBook — Double-Entry Accounting Engine

A small-business double-entry bookkeeping engine in C# (.NET 8, zero external
dependencies): a chart of accounts, balanced journal entries, trial balance,
income statement, balance sheet and account ledgers, with a JSON store, an
HTTP API and a CLI.

## Why double-entry

Every transaction is recorded as a journal entry whose debits equal its
credits. That single invariant is what makes the books auditable: the trial
balance must always balance, and the balance sheet must always balance. An
entry that does not balance is rejected, never stored. Posted entries are
immutable — a mistake is fixed by posting a reversing entry, never by editing
history.

## Layout

- `src/LedgerBook.Core` — domain model, ledger engine, reports, JSON store, CSV import
- `src/LedgerBook.Cli` — `ledger` command-line tool
- `src/LedgerBook.Api` — minimal HTTP API (Kestrel)
- `tests/LedgerBook.Tests` — xUnit tests

## Quick start

```bash
dotnet build
# CLI
dotnet run --project src/LedgerBook.Cli -- init --file books/demo.json
dotnet run --project src/LedgerBook.Cli -- account add --file books/demo.json --code 1000 --name Cash --type Asset
dotnet run --project src/LedgerBook.Cli -- entry add --file books/demo.json \
  --date 2026-12-07 --desc "Owner invests cash" \
  --line 1000:Dr:5000 --line 3000:Cr:5000
dotnet run --project src/LedgerBook.Cli -- report trial-balance --file books/demo.json
# API
dotnet run --project src/LedgerBook.Api -- --file books/demo.json --urls http://localhost:5000
```

## CLI reference

| Command | What it does |
| --- | --- |
| `init --file <book.json>` | Create a new empty book |
| `account add --file … --code 1000 --name Cash --type Asset [--parent 1000]` | Add an account |
| `account list --file …` | List the chart of accounts |
| `entry add --file … --date … --desc … --line CODE:Dr:amount --line CODE:Cr:amount` | Post a balanced journal entry |
| `entry list --file …` | List posted entries |
| `entry reverse --file … --id <guid> --date …` | Reverse an entry (history is never edited) |
| `report trial-balance --file … [--as-of …]` | Trial balance; exit code 3 if out of balance |
| `report income --file … --from … --to …` | Income statement for a period |
| `report balance-sheet --file … [--as-of …]` | Balance sheet (assets = liabilities + equity + net income) |
| `ledger --file … --account 1000 [--from …] [--to …]` | Running ledger of one account |
| `import --file … --csv entries.csv` | Import journal entries from CSV (see `examples/demo-entries.csv`) |

## HTTP API

The API serves the same book over HTTP (Kestrel, no extra dependencies).
Start it with `--file <book.json> --urls http://localhost:5000`.

| Method | Endpoint | Notes |
| --- | --- | --- |
| `GET` | `/` | Book summary |
| `GET` | `/accounts` | Chart of accounts |
| `POST` | `/accounts` | `{code, name, type, parentCode?, description?}` |
| `GET` | `/entries[?account=1000]` | Posted entries |
| `POST` | `/entries` | `{date, description, reference?, lines:[{accountCode, debit, credit}]}` |
| `POST` | `/entries/{id}/reverse` | `{date, description?}` |
| `GET` | `/reports/trial-balance[?asOf=…]` | Trial balance |
| `GET` | `/reports/income-statement?from=…&to=…` | Income statement |
| `GET` | `/reports/balance-sheet[?asOf=…]` | Balance sheet |
| `GET` | `/accounts/{code}/ledger[?from=…&to=…]` | Account ledger |

Invalid requests return `400` with `{"error": "..."}`.

## Example

```
$ ledger report trial-balance --file books/demo.json
Trial Balance — Demo Co as of 2026-01-31
Code     Account                             Debit       Credit
1000     Cash                              9000.00         0.00
1100     Accounts Receivable               1500.00         0.00
1500     Equipment                         2000.00         0.00
3000     Owner's Equity                       0.00     10000.00
4000     Sales Revenue                        0.00      3000.00
5000     Rent Expense                       500.00         0.00
         TOTAL                            13000.00     13000.00
Balanced.
```

## Tests

```bash
dotnet test
```

## Design decisions

1. **Decimal money, always.** Amounts are `decimal`, rounded to two places at
   the boundary. Binary floating point never touches money.
2. **Balance is enforced at post time, not at report time.** An unbalanced
   entry throws before it reaches the store, so every report reads from a
   provably balanced book.
3. **Append-only history.** Entries are immutable; corrections are reversing
   entries. The audit trail is the data, not a log bolted on later.
4. **Single JSON file store with atomic writes.** The whole book is one file,
   written via temp-file + rename, so a crash mid-save never leaves a torn
   book. No database to install.
