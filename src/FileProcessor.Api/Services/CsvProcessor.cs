using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using FileProcessor.Api.Models;

namespace FileProcessor.Api.Services;

public class CsvProcessor
{
    private static readonly CsvConfiguration Configuration = new(CultureInfo.InvariantCulture)
    {
        TrimOptions = TrimOptions.Trim
    };

    public async Task<CsvSummary> SummarizeAsync(Stream stream, string column, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream);
        using var csv = new CsvReader(reader, Configuration);

        try
        {
            return await SummarizeAsync(csv, column, cancellationToken);
        }
        catch (CsvHelperException ex)
        {
            throw new InvalidCsvException($"The file is not valid CSV (line {csv.Parser.RawRow}).", ex);
        }
        catch (OverflowException ex)
        {
            throw new InvalidCsvException($"The values in column '{column}' are too large to add up.", ex);
        }
    }

    private static async Task<CsvSummary> SummarizeAsync(CsvReader csv, string column, CancellationToken cancellationToken)
    {
        if (!await csv.ReadAsync() || !csv.ReadHeader())
        {
            throw new InvalidCsvException("The file is empty.");
        }

        var headers = csv.HeaderRecord!;
        var columnIndex = Array.FindIndex(headers, h => h.Equals(column, StringComparison.OrdinalIgnoreCase));
        if (columnIndex < 0)
        {
            throw new InvalidCsvException($"Column '{column}' was not found. Available columns: {string.Join(", ", headers)}.");
        }

        var rows = 0;
        var skipped = 0;
        decimal sum = 0;
        var min = decimal.MaxValue;
        var max = decimal.MinValue;

        while (await csv.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            rows++;

            // NumberStyles.Float leaves out thousands separators, otherwise "1,5" would be read as 15
            if (!csv.TryGetField<string>(columnIndex, out var field)
                || !decimal.TryParse(field, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                skipped++;
                continue;
            }

            sum += value;
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        var counted = rows - skipped;
        if (counted == 0)
        {
            throw new InvalidCsvException($"Column '{column}' has no numeric values.");
        }

        return new CsvSummary(headers[columnIndex], rows, skipped, sum, sum / counted, min, max);
    }
}
