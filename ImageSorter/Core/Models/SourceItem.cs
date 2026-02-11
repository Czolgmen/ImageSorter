namespace ImageSorter.Core.Models;

public sealed record SourceItem(
    string FullPath,
    string RelativeDirectory,
    SourceKind Kind);
