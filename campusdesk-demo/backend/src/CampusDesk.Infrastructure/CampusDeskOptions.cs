namespace CampusDesk.Infrastructure;

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    public string SecretKey { get; set; } = string.Empty;
    public int TokenTtlHours { get; set; } = 24;
}

public sealed class LibraryStorageOptions
{
    public const string SectionName = "LibraryStorage";

    public string UploadsPath { get; set; } = "../../data/library_pdfs";
    public int MaxPdfMb { get; set; } = 15;
}
