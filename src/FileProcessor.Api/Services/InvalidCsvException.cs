namespace FileProcessor.Api.Services;

public class InvalidCsvException(string message, Exception? innerException = null)
    : Exception(message, innerException);
