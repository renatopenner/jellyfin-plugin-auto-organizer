using System.Text.RegularExpressions;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.AutoOrganizer.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Providers;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.IO;
using MediaBrowser.Model.Tasks;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.AutoOrganizer.ScheduledTasks;

/// <summary>
/// Scheduled task that cleans promo/ad clips, routes TV episodes out of torrent folders, and refreshes incomplete metadata.
/// </summary>
public partial class AutoOrganizerTask : IScheduledTask
{
    private static readonly HashSet<string> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mkv", ".mp4", ".avi", ".mov", ".m4v", ".srt", ".ass", ".ssa", ".vtt"
    };

    private readonly ILibraryManager _libraryManager;
    private readonly IProviderManager _providerManager;
    private readonly IFileSystem _fileSystem;
    private readonly ILogger<AutoOrganizerTask> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AutoOrganizerTask"/> class.
    /// </summary>
    public AutoOrganizerTask(
        ILibraryManager libraryManager,
        IProviderManager providerManager,
        IFileSystem fileSystem,
        ILogger<AutoOrganizerTask> logger)
    {
        _libraryManager = libraryManager;
        _providerManager = providerManager;
        _fileSystem = fileSystem;
        _logger = logger;
    }

    /// <inheritdoc />
    public string Name => "Auto Organizer (Clean Ads, Route Series & Fix Metadata)";

    /// <inheritdoc />
    public string Key => "AutoOrganizerTask";

    /// <inheritdoc />
    public string Description =>
        "Removes torrent promo clips (e.g. BLUDV.mp4), moves misclassified TV episodes into the TV library folder, and refreshes items missing metadata or posters.";

    /// <inheritdoc />
    public string Category => "Library";

    [GeneratedRegex(@"^(?:bludv|wolverdon(?:filmes)?|comando(?:torrents|filmes)?|baixe[\s._-]*do[\s._-]*original|acesse[\s._-]*o[\s._-]*original|www\.[a-z0-9.-]+\.[a-z]{2,}|promo(?:cao)?|propaganda|leia[\s._-]*antes)$", RegexOptions.IgnoreCase)]
    private static partial Regex AdFilenameRegex();

    [GeneratedRegex(@"(?:^|[.\s_-])[ST]?(\d{1,2})[Ex](\d{1,2})(?:-\d{1,2})*(?:$|[.\s_-])", RegexOptions.IgnoreCase)]
    private static partial Regex EpisodeRegex();

    [GeneratedRegex(@"^(?:www\.[a-z0-9.-]+\.[a-z]{2,}\s*[-–—]\s*|\[[^\]]+\]\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex SitePrefixRegex();

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        var config = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var items = _libraryManager.GetItemList(new InternalItemsQuery
        {
            IncludeItemTypes = [BaseItemKind.Movie, BaseItemKind.Episode, BaseItemKind.Series],
            Recursive = true
        });

        var total = Math.Max(items.Count, 1);
        var routedAny = false;

        for (var i = 0; i < items.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress.Report((double)i / total * 100);

            var item = items[i];
            if (config.EnableAdCleaner && IsAdVideo(item, config.MaxAdDurationSeconds))
            {
                _logger.LogInformation("AutoOrganizer: Ad video detected: {Path}", item.Path);
                if (!config.DryRun)
                {
                    _libraryManager.DeleteItem(item, new DeleteOptions { DeleteFileLocation = true }, true);
                }

                continue;
            }

            if (config.EnableSeriesRouter && item.GetBaseItemKind() == BaseItemKind.Movie && TryRouteEpisode(item, config))
            {
                routedAny = true;
                continue;
            }

            if (config.EnableMissingMetadataRefresh && NeedsMetadataRefresh(item))
            {
                _logger.LogInformation("AutoOrganizer: Queuing metadata refresh for {Name}", item.Name);
                if (!config.DryRun)
                {
                    _providerManager.QueueRefresh(
                        item.Id,
                        new MetadataRefreshOptions(new DirectoryService(_fileSystem))
                        {
                            MetadataRefreshMode = MetadataRefreshMode.FullRefresh,
                            ImageRefreshMode = MetadataRefreshMode.FullRefresh,
                            ReplaceAllMetadata = true,
                            ReplaceAllImages = true
                        },
                        RefreshPriority.Low);
                }
            }
        }

        if (routedAny && !config.DryRun)
        {
            await _libraryManager.ValidateMediaLibrary(new Progress<double>(), cancellationToken).ConfigureAwait(false);
        }

        progress.Report(100);
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers()
    {
        return
        [
            new TaskTriggerInfo
            {
                Type = TaskTriggerInfoType.IntervalTrigger,
                IntervalTicks = TimeSpan.FromHours(1).Ticks
            }
        ];
    }

    private static bool IsAdVideo(BaseItem item, int maxSeconds)
    {
        var kind = item.GetBaseItemKind();
        if (kind != BaseItemKind.Movie && kind != BaseItemKind.Episode)
        {
            return false;
        }

        var stem = string.IsNullOrWhiteSpace(item.Path)
            ? item.Name?.Trim() ?? string.Empty
            : Path.GetFileNameWithoutExtension(item.Path).Trim();

        if (string.IsNullOrEmpty(stem) || !AdFilenameRegex().IsMatch(stem))
        {
            return false;
        }

        var maxTicks = TimeSpan.FromSeconds(maxSeconds).Ticks;
        return item.RunTimeTicks is null || item.RunTimeTicks <= maxTicks;
    }

    private bool TryRouteEpisode(BaseItem item, PluginConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(item.Path) ||
            string.IsNullOrWhiteSpace(config.TorrentsFolderPath) ||
            string.IsNullOrWhiteSpace(config.TvLibraryRootPath))
        {
            return false;
        }

        var normalizedItemPath = item.Path.Replace('\\', '/');
        var normalizedTorrents = config.TorrentsFolderPath.Replace('\\', '/').TrimEnd('/');
        if (!normalizedItemPath.StartsWith(normalizedTorrents + "/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var fileName = Path.GetFileNameWithoutExtension(item.Path);
        var match = EpisodeRegex().Match(fileName);
        if (!match.Success)
        {
            return false;
        }

        var season = int.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var rawTitle = fileName[..match.Index].Replace('.', ' ').Replace('_', ' ');
        rawTitle = SitePrefixRegex().Replace(rawTitle, string.Empty).Trim(' ', '-', '–', '[', ']', '(', ')');
        if (string.IsNullOrWhiteSpace(rawTitle))
        {
            return false;
        }

        var safeSeries = string.Concat(rawTitle.Split(Path.GetInvalidFileNameChars())).Trim();
        var destDir = Path.Combine(config.TvLibraryRootPath, safeSeries, $"Season {season:D2}");

        _logger.LogInformation("AutoOrganizer: Routing TV episode {File} -> {DestDir}", item.Path, destDir);
        if (config.DryRun)
        {
            return true;
        }

        if (!File.Exists(item.Path))
        {
            return false;
        }

        Directory.CreateDirectory(destDir);
        var srcDir = Path.GetDirectoryName(item.Path)!;
        var stem = Path.GetFileNameWithoutExtension(item.Path);

        foreach (var candidate in Directory.GetFiles(srcDir))
        {
            var ext = Path.GetExtension(candidate);
            var candidateStem = Path.GetFileNameWithoutExtension(candidate);
            if (MediaExtensions.Contains(ext) &&
                (string.Equals(candidate, item.Path, StringComparison.OrdinalIgnoreCase) ||
                 candidateStem.StartsWith(stem, StringComparison.OrdinalIgnoreCase)))
            {
                var destFile = Path.Combine(destDir, Path.GetFileName(candidate));
                File.Move(candidate, destFile, overwrite: true);
            }
            else if (string.Equals(ext, ".nfo", StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(candidate);
            }
        }

        if (Directory.GetFileSystemEntries(srcDir).Length == 0)
        {
            Directory.Delete(srcDir);
        }

        return true;
    }

    private static bool NeedsMetadataRefresh(BaseItem item)
    {
        if (item.IsLocked)
        {
            return false;
        }

        var hasOverview = !string.IsNullOrWhiteSpace(item.Overview);
        var hasPrimaryImage = item.HasImage(ImageType.Primary);
        return !hasOverview || !hasPrimaryImage;
    }
}
