namespace JwtTokenWithIdentity.Data;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Convenient for development. In production prefer running migrations from the pipeline
    /// (<c>dotnet ef migrations bundle</c>) so several instances never migrate at the same time.
    /// </summary>
    public bool MigrateOnStartup { get; init; }
}
