namespace FileProcessor.Api.Models;

public record CsvSummary(
    string Column,
    int RowCount,
    int SkippedRows,
    decimal Sum,
    decimal Average,
    decimal Min,
    decimal Max);
