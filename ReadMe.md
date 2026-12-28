# File Processor

A small ASP.NET Core service that takes a CSV upload, calculates the sum, average, min and max of one column, and keeps track of the files it has processed.

## Run it

### With Docker

Build the image:

```
docker build -t file-processor .
```

Then run it in production mode, which is the default:

```
docker run --rm -p 8080:8080 -e ApiKey=choose-a-key -v file-processor-data:/app/data file-processor
```

Or in development mode, which also serves the API docs at `http://localhost:8080/scalar`:

```
docker run --rm -p 8080:8080 -e ApiKey=choose-a-key -e ASPNETCORE_ENVIRONMENT=Development -v file-processor-data:/app/data file-processor
```

The service listens on `http://localhost:8080` either way. The volume keeps the processing history when the container is replaced.

### With the .NET 10 SDK

```
dotnet run --project src/FileProcessor.Api
```

This listens on `http://localhost:5248` and uses the key `local-dev-key` from `appsettings.Development.json`. That key is only for local development. Anywhere else, set the `ApiKey` environment variable. The app won't start without one.

### API docs

In development mode, open `/scalar` to browse the API and send requests. Enter the API key under Authentication first. With `dotnet run`, the address is `http://localhost:5248/scalar`. The docs are not served in production mode.

## Test it

```
dotnet test
```

## Endpoints

Everything under `/api` needs the key in an `X-Api-Key` header. A missing or wrong key gets a `401`.

| Method | Path | Description |
| --- | --- | --- |
| POST | `/api/files` | Process a CSV file |
| GET | `/api/files/report` | Counts and details of processed files |
| GET | `/health` | Health check, no key needed |

The examples below use the Docker port and key. On Windows PowerShell, use `curl.exe` instead of `curl`.

### Upload a file

Send a multipart form with the `file` and the name of the `column` to summarize. The first row of the file must be the header. Column names are not case sensitive.

```
curl -H "X-Api-Key: choose-a-key" -F "file=@samples/sales.csv" -F "column=price" http://localhost:8080/api/files
```

```json
{
  "column": "price",
  "rowCount": 5,
  "skippedRows": 1,
  "sum": 87.74,
  "average": 21.935,
  "min": 1.25,
  "max": 49.99
}
```

Rows where the column is blank or not a number are left out of the calculation and counted in `skippedRows`. Numbers use a dot for decimals. Values with thousands separators, like `1,200`, are skipped.

Errors come back as problem details JSON:

| Status | Reason |
| --- | --- |
| 400 | Missing form field, unknown column, no numeric values or malformed CSV |
| 401 | Missing or invalid API key |
| 413 | Request is over 10 MB |
| 415 | Not a `.csv` file |

### Get the report

```
curl -H "X-Api-Key: choose-a-key" http://localhost:8080/api/files/report
```

```json
{
  "total": 2,
  "succeeded": 1,
  "failed": 1,
  "recentFiles": [
    {
      "fileName": "sales.csv",
      "sizeInBytes": 166,
      "processedAt": "2026-12-28T18:23:25.3818805+00:00",
      "durationMs": 0.8851,
      "succeeded": false,
      "error": "Column 'nope' was not found. Available columns: date, item, quantity, price."
    },
    {
      "fileName": "sales.csv",
      "sizeInBytes": 166,
      "processedAt": "2026-12-28T18:23:25.2936116+00:00",
      "durationMs": 17.038,
      "succeeded": true,
      "error": null
    }
  ]
}
```

## How tracking works

Each CSV that gets as far as processing is recorded with its name, size, start time, duration and result. Requests rejected earlier (bad key, wrong file type, missing field, too large) are not. The same details are written to the log.

The report lists the latest 100 files, newest first, while the counts cover every file in the history.

The report is served from memory. Each entry is also added to `data/processed-files.jsonl`, one JSON object per line, and that file is read at startup to restore the report. Set `Tracking__FilePath` to store it somewhere else, or delete the file while the app is stopped to start over. The uploaded CSVs themselves are not kept.

The file is meant for a single instance and is never trimmed. A database would be the next step for running several instances or keeping a long history.
