namespace ImageSorter.Core.Models;

public sealed record ArchiveImageEntry(
    string ArchivePath,
    string EntryPath,
    string RelativeDirectory,
    byte[] Content);
