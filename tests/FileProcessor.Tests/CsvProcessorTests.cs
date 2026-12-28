using System.Text;
using FileProcessor.Api.Models;
using FileProcessor.Api.Services;

namespace FileProcessor.Tests;

public class CsvProcessorTests
{
    private static Task<CsvSummary> Summarize(string csv, string column)
    {
        var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        return new CsvProcessor().SummarizeAsync(stream, column, CancellationToken.None);
    }

    [Fact]
    public async Task Summarizes_the_requested_column()
    {
        var summary = await Summarize("item,price\npen,1.50\nbook,10\nbag,24.50\n", "price");

        Assert.Equal(new CsvSummary("price", 3, 0, 36m, 12m, 1.5m, 24.5m), summary);
    }

    [Fact]
    public async Task Column_name_is_case_insensitive()
    {
        var summary = await Summarize("Item,Price\npen,2\n", "PRICE");

        Assert.Equal("Price", summary.Column);
    }

    [Fact]
    public async Task Handles_commas_inside_quotes()
    {
        var summary = await Summarize("item,price\n\"pen, blue\",2\n\"pen, red\",4\n", "price");

        Assert.Equal(3m, summary.Average);
    }

    [Theory]
    [InlineData("n/a")]
    [InlineData("")]
    [InlineData("\"1,5\"")]
    public async Task Skips_values_that_are_not_numbers(string value)
    {
        var summary = await Summarize($"item,price\npen,2\nbook,{value}\nbag,4\n", "price");

        Assert.Equal(3, summary.RowCount);
        Assert.Equal(1, summary.SkippedRows);
        Assert.Equal(3m, summary.Average);
    }

    [Fact]
    public async Task Skips_rows_that_are_missing_the_column()
    {
        var summary = await Summarize("item,price\npen,2\nbook\n", "price");

        Assert.Equal(1, summary.SkippedRows);
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("item,qty\npen,1\n", "not found")]
    [InlineData("item,price\n", "no numeric values")]
    [InlineData("item,price\npen,abc\n", "no numeric values")]
    [InlineData("item,price\npen,1\"2\n", "not valid CSV")]
    [InlineData("item,price\npen,79228162514264337593543950335\nbook,79228162514264337593543950335\n", "too large")]
    public async Task Rejects_files_it_cannot_summarize(string csv, string expectedMessage)
    {
        var ex = await Assert.ThrowsAsync<InvalidCsvException>(() => Summarize(csv, "price"));

        Assert.Contains(expectedMessage, ex.Message);
    }
}
