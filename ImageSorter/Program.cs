using ImageSorter.Application;
using ImageSorter.Configuration;
using ImageSorter.Core.Interfaces;
using ImageSorter.Infrastructure.Exif;
using ImageSorter.Infrastructure.Scanning;
using ImageSorter.Infrastructure.Watching;

var options = SorterOptions.FromArgs(args);
Directory.CreateDirectory(options.SourceRoot);
Directory.CreateDirectory(options.OutputRoot);

ISourceScanner scanner = new SourceScanner(options);
IExifReader exifReader = new ExifReader();
ISourceProcessor processor = new ExifSourceProcessor(exifReader);
IWatchService watchService = new RecursiveWatchService(options);

var app = new SorterApplication(scanner, processor, watchService, options);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cts.Cancel();
};

await app.RunAsync(cts.Token);
