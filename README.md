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
