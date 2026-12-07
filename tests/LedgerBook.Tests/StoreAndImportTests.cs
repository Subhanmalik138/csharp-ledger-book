using LedgerBook.Core;

namespace LedgerBook.Tests;

public sealed class StoreAndImportTests
{
    [Fact]
    public void JsonStore_RoundTripsBook()
    {
        var book = SampleBook.Create();
        var path = Path.Combine(Path.GetTempPath(), $"ledgerbook-{Guid.NewGuid():N}.json");
        try
        {
            JsonBookStore.Save(book, path);
            var loaded = JsonBookStore.Load(path);

            Assert.Equal("Demo Co", loaded.Name);
            Assert.Equal("USD", loaded.Currency);
            Assert.Equal(6, loaded.Accounts.Count);
            Assert.Equal(5, loaded.Entries.Count);
            Assert.Equal(9000m, loaded.AccountBalance("1000"));
            Assert.Equal("Owner investment", loaded.Entries[0].Description);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void JsonStore_LoadMissingFile_Throws()
    {
        Assert.Throws<LedgerException>(() =>
            JsonBookStore.Load(Path.Combine(Path.GetTempPath(), $"nope-{Guid.NewGuid():N}.json")));
    }

    [Fact]
    public void CsvImport_GroupsRowsIntoEntries()
    {
        var book = SampleBook.Create();
        var csv = Path.Combine(Path.GetTempPath(), $"entries-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(csv, """
                date,description,reference,account,debit,credit
                2026-02-01,Consulting fee,INV-1,1000,800,0
                2026-02-01,Consulting fee,INV-1,4000,0,800
                2026-02-02,Buy supplies,,5000,120,0
                2026-02-02,Buy supplies,,1000,0,120
                """);
            var result = CsvImporter.Import(book, csv);

            Assert.Equal(2, result.EntriesPosted);
            Assert.Empty(result.Errors);
            Assert.Equal(7, book.Entries.Count);
            Assert.Equal(9680m, book.AccountBalance("1000")); // 9000 + 800 - 120
        }
        finally
        {
            if (File.Exists(csv)) File.Delete(csv);
        }
    }

    [Fact]
    public void CsvImport_SkipsBadRowsAndReportsThem()
    {
        var book = SampleBook.Create();
        var csv = Path.Combine(Path.GetTempPath(), $"bad-{Guid.NewGuid():N}.csv");
        try
        {
            File.WriteAllText(csv, """
                date,description,reference,account,debit,credit
                2026-02-01,Good entry,,1000,100,0
                2026-02-01,Good entry,,4000,0,100
                not-a-date,Bad date,,1000,50,0
                2026-02-03,Unbalanced,,1000,50,0
                2026-02-03,Unbalanced,,4000,0,40
                """);
            var result = CsvImporter.Import(book, csv);

            Assert.Equal(1, result.EntriesPosted);
            Assert.Equal(2, result.Errors.Count);
            Assert.Equal(6, book.Entries.Count);
        }
        finally
        {
            if (File.Exists(csv)) File.Delete(csv);
        }
    }

    [Fact]
    public void CsvSplit_HandlesQuotedCommas()
    {
        var fields = CsvImporter.SplitCsvLine("2026-02-01,\"Fee, consulting\",,1000,800,0");
        Assert.Equal(6, fields.Length);
        Assert.Equal("Fee, consulting", fields[1]);
    }
}
