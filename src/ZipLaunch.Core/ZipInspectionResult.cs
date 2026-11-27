namespace ZipLaunch.Core;

public sealed record ZipEntryCandidate(string FullName, string SafeFileName, long UncompressedLength);

public abstract record ZipInspectionResult
{
    private ZipInspectionResult() { }

    public sealed record SingleFile(ZipEntryCandidate Entry) : ZipInspectionResult;
    public sealed record Empty : ZipInspectionResult;
    public sealed record MultipleFiles(int FileCount) : ZipInspectionResult;
    public sealed record NestedZip(ZipEntryCandidate Entry) : ZipInspectionResult;
    public sealed record FileNotFound(string Path) : ZipInspectionResult;
    public sealed record UnreadableArchive(string Reason) : ZipInspectionResult;
}
