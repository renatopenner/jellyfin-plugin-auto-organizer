using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.AutoOrganizer.Configuration;

/// <summary>
/// Configuration options for Auto Organizer.
/// </summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>
    /// Gets or sets a value indicating whether torrent ad/promo clips should be deleted.
    /// </summary>
    public bool EnableAdCleaner { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum duration in seconds for a matching clip to be considered an ad.
    /// </summary>
    public int MaxAdDurationSeconds { get; set; } = 300;

    /// <summary>
    /// Gets or sets a value indicating whether TV episodes found inside TorrentsFolderPath should be moved to TvLibraryRootPath.
    /// </summary>
    public bool EnableSeriesRouter { get; set; } = true;

    /// <summary>
    /// Gets or sets the server path where raw torrent downloads arrive.
    /// </summary>
    public string TorrentsFolderPath { get; set; } = "/WD_2TB_01_FilmesESeries/torrents";

    /// <summary>
    /// Gets or sets the server path of the TV Shows library root on the same disk.
    /// </summary>
    public string TvLibraryRootPath { get; set; } = "/WD_2TB_01_FilmesESeries/media/tv";

    /// <summary>
    /// Gets or sets a value indicating whether items missing overview or primary image should be queued for refresh.
    /// </summary>
    public bool EnableMissingMetadataRefresh { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether changes should only be logged without modifying files.
    /// </summary>
    public bool DryRun { get; set; } = false;
}
