namespace Financials.Api.Logging;

public sealed class LogSinkOptions
{
    public const string SectionName = "Logs";

    public ConsoleSinkOptions Console { get; init; } = new();

    public FileSinkOptions File { get; init; } = new();

    public DatabaseSinkOptions Database { get; init; } = new();

    public SeqSinkOptions Seq { get; init; } = new();
}

public sealed class ConsoleSinkOptions
{
    public bool Enabled { get; init; } = true;
}

public sealed class FileSinkOptions
{
    public bool Enabled { get; init; } = true;

    public string Path { get; init; } = "logs/log-.json";
}

public sealed class DatabaseSinkOptions
{
    public bool Enabled { get; init; }

    public string TableName { get; init; } = "logs";
}

public sealed class SeqSinkOptions
{
    public bool Enabled { get; init; }

    public string Url { get; init; } = "http://localhost:5341";
}
