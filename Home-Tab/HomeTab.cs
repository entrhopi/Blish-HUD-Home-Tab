using Blish_HUD;
using Blish_HUD.Common.UI.Views;
using Blish_HUD.Content;
using Blish_HUD.Controls;
using Blish_HUD.Graphics.UI;
using Blish_HUD.Gw2WebApi;
using Blish_HUD.Input;
using Blish_HUD.Modules;
using Blish_HUD.Modules.Managers;
using Blish_HUD.Modules.UI.Views;
using Blish_HUD.Settings.UI.Views;
using Blish_HUD.Settings;
using entrhopi.HomeTab.Contracts;
using Gw2Sharp;
using Gw2Sharp.WebApi;
using Gw2Sharp.WebApi.Exceptions;
using Gw2Sharp.WebApi.Http;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended.BitmapFonts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.Composition;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using TokenPermission = Gw2Sharp.WebApi.V2.Models.TokenPermission;
using static Blish_HUD.GameService;

namespace entrhopi.HomeTab
{
    internal enum HomeTabQuadrant
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight
    }

    [Export(typeof(Blish_HUD.Modules.Module))]
    public class Module : Blish_HUD.Modules.Module
    {

        private const string NewModulesFeedUrl = "https://pkgs.blishhud.com/new-modules.xml";
        private const string ModuleUpdatesFeedUrl = "https://pkgs.blishhud.com/module-updates.xml";
        private const string GuildWarsFeedUrl = "https://www.guildwars2.com/en/feed/";
        private const string GameUpdatesFeedUrl = "https://en-forum.guildwars2.com/forum/6-game-update-notes.xml/";
        private const string UpcomingEventsFeedUrl = "https://en-forum.guildwars2.com/events.xml/";
        private const string DailiesUrl = "https://api.guildwars2.com/v2/account/wizardsvault/daily";
        private const string WeekliesUrl = "https://api.guildwars2.com/v2/account/wizardsvault/weekly";
        private const string NoneBlockId = "";
        private const string LatestNewsBlockId = "entrhopi.home.latest-news";
        private const string LatestGameUpdateBlockId = "entrhopi.home.latest-game-update";
        private const string Gw2NewsBlockId = "entrhopi.home.gw2-news";
        private const string DailiesBlockId = "entrhopi.home.dailies";
        private const string WeekliesBlockId = "entrhopi.home.weeklies";
        private const string ModuleUpdatesBlockId = "entrhopi.home.module-updates";
        private const string NewModulesBlockId = "entrhopi.home.new-modules";
        private const string BlishModulesBlockId = "entrhopi.home.blish-modules";
        private const string UpcomingEventsBlockId = "entrhopi.home.upcoming-events";
        private const int HeadingHeight = 36;
        private const int QuadrantGap = 8;
        private const int SidebarWidth = 30;
        private const int SidebarGap = 6;
        private const int FeedItemHeight = 60;
        private const int FeedDateWidth = 52;
        private const int ModuleTabStripHeight = 36;
        private const int HourlyRefreshMaxOffsetSeconds = 10 * 60;

        private static readonly Color ActiveTabColor = Color.FromNonPremultiplied(55, 55, 55, 255);
        private static readonly AsyncTexture2D FeedItemFadeTexture = AsyncTexture2D.FromAssetId(156044);
        private static readonly AsyncTexture2D RefreshIconTexture = AsyncTexture2D.FromAssetId(156749);
        private static readonly AsyncTexture2D RefreshIconHoverTexture = AsyncTexture2D.FromAssetId(156750);
        private static readonly AsyncTexture2D SettingsIconTexture = AsyncTexture2D.FromAssetId(157109);
        private static readonly AsyncTexture2D SettingsIconHoverTexture = AsyncTexture2D.FromAssetId(157110);

        private static readonly XNamespace DcNamespace = "http://purl.org/dc/elements/1.1/";
        private static readonly Regex HtmlTagRegex = new Regex(@"<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex HtmlBreakRegex = new Regex(@"<\s*(br|/p|/div|/h[1-6]|/li|/tr)\s*/?>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex HtmlWhitespaceRegex = new Regex(@"[ \t\f\v]+", RegexOptions.Compiled);

        private static readonly Logger Logger = Logger.GetLogger<Module>();

        #region Service Managers
        internal SettingsManager SettingsManager => this.ModuleParameters.SettingsManager;
        internal ContentsManager ContentsManager => this.ModuleParameters.ContentsManager;
        internal DirectoriesManager DirectoriesManager => this.ModuleParameters.DirectoriesManager;
        internal Gw2ApiManager Gw2ApiManager => this.ModuleParameters.Gw2ApiManager;
        #endregion

        private WindowTab _moduleTab;

        private Texture2D _homeIcon;

        private readonly List<RssItem> _newModules = new List<RssItem>();
        private readonly List<RssItem> _moduleUpdates = new List<RssItem>();
        private readonly List<RssItem> _guildWarsNews = new List<RssItem>();
        private readonly List<RssItem> _gameUpdates = new List<RssItem>();
        private readonly List<RssItem> _upcomingEvents = new List<RssItem>();
        private VaultData _dailiesData;
        private VaultData _weekliesData;
        private readonly Dictionary<string, Task<bool>> _feedLoads = new Dictionary<string, Task<bool>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _failedFeeds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<RssItem>> _feedCache = new Dictionary<string, List<RssItem>>(StringComparer.OrdinalIgnoreCase);
        private readonly object _feedCacheLock = new object();
        private string _cacheDirectory;
        private string _dailiesMessage = string.Empty;
        private string _weekliesMessage = string.Empty;
        private Panel _dailiesPanel;
        private Panel _weekliesPanel;
        private Panel _homeTabPanel;
        private Panel _topLeftPanel;
        private Panel _topRightPanel;
        private Panel _bottomLeftPanel;
        private Panel _bottomRightPanel;
        private Panel _sidebarPanel;
        private Gw2Client _rawApiClient;
        private bool _dailiesDirty;
        private bool _dailiesNeedsRetry;
        private bool _dailiesLoading;
        private bool _dailiesLoaded;
        private DateTime _nextDailiesAttempt = DateTime.MinValue;
        private bool _weekliesDirty;
        private bool _weekliesNeedsRetry;
        private bool _weekliesLoading;
        private bool _weekliesLoaded;
        private DateTime _nextWeekliesAttempt = DateTime.MinValue;
        private SettingEntry<string> _topLeftBlock;
        private SettingEntry<string> _topRightBlock;
        private SettingEntry<string> _bottomLeftBlock;
        private SettingEntry<string> _bottomRightBlock;
        private SettingEntry<int> _leftColumnSplit;
        private SettingEntry<int> _rightColumnSplit;
        private bool _normalizingAssignments;
        private bool _blishModulesShowNewModules;
        private int _refreshVersion;
        private DateTime _nextHourlyFeedRefresh;
        private readonly Random _refreshRandom = new Random();
        private readonly Random _feedStaggerRandom = new Random();
        private readonly object _feedStartLock = new object();
        private DateTime _nextFeedRequestStartUtc = DateTime.MinValue;
        private bool _feedsDirty;

        internal event EventHandler AssignmentsChanged;
        internal event EventHandler BlocksChanged;

        internal string TabName => HomeTabStrings.TabName;

        [ImportingConstructor]
        public Module([Import("ModuleParameters")] ModuleParameters moduleParameters) : base(moduleParameters) { }

        protected override void DefineSettings(SettingCollection settings)
        {
            _topLeftBlock = settings.DefineSetting(
                "TopLeftBlock",
                LatestNewsBlockId,
                () => HomeTabStrings.TopLeft,
                () => HomeTabStrings.TopLeftDescription);

            _topRightBlock = settings.DefineSetting(
                "TopRightBlock",
                DailiesBlockId,
                () => HomeTabStrings.TopRight,
                () => HomeTabStrings.TopRightDescription);

            _bottomLeftBlock = settings.DefineSetting(
                "BottomLeftBlock",
                Gw2NewsBlockId,
                () => HomeTabStrings.BottomLeft,
                () => HomeTabStrings.BottomLeftDescription);

            _bottomRightBlock = settings.DefineSetting(
                "BottomRightBlock",
                BlishModulesBlockId,
                () => HomeTabStrings.BottomRight,
                () => HomeTabStrings.BottomRightDescription);

            _leftColumnSplit = settings.DefineSetting(
                "LeftColumnSplit",
                40,
                () => HomeTabStrings.LeftColumnSplit,
                () => HomeTabStrings.LeftColumnSplitDescription);

            _rightColumnSplit = settings.DefineSetting(
                "RightColumnSplit",
                50,
                () => HomeTabStrings.RightColumnSplit,
                () => HomeTabStrings.RightColumnSplitDescription);

            _topLeftBlock.SettingChanged += OnAssignmentChanged;
            _topRightBlock.SettingChanged += OnAssignmentChanged;
            _bottomLeftBlock.SettingChanged += OnAssignmentChanged;
            _bottomRightBlock.SettingChanged += OnAssignmentChanged;
            _leftColumnSplit.SettingChanged += OnColumnSplitChanged;
            _rightColumnSplit.SettingChanged += OnColumnSplitChanged;
        }

        public override IView GetSettingsView()
        {
            return new HomeTabSettingsView(this);
        }

        protected override void Initialize()
        {
            _homeIcon = ContentsManager.GetTexture("255369.png");
            _cacheDirectory = DirectoriesManager.GetFullDirectoryPath("hometab");
            LoadFeedCache();
        }

        protected override Task LoadAsync()
        {
            _ = LoadAssignedBlockDataInBackgroundAsync();
            return Task.CompletedTask;
        }

        private async Task LoadAssignedBlockDataInBackgroundAsync()
        {
            try
            {
                await EnsureAssignedBlockDataAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to load Home Tab block data.");
            }
        }

        private async Task WaitForFeedRequestSlotAsync()
        {
            DateTime startAt;

            lock (_feedStartLock)
            {
                var now = DateTime.UtcNow;
                var earliest = _nextFeedRequestStartUtc > now ? _nextFeedRequestStartUtc : now;
                startAt = earliest;
                _nextFeedRequestStartUtc = earliest.AddSeconds(_feedStaggerRandom.Next(5, 16));
            }

            var delay = startAt - DateTime.UtcNow;
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay).ConfigureAwait(false);
            }
        }

        private async Task<bool> LoadFeed(string url, List<RssItem> target, bool preserveHtmlLines = false)
        {
            try
            {
                await WaitForFeedRequestSlotAsync().ConfigureAwait(false);

                using (var client = new WebClient())
                {
                    // WebClient defaults to the system ANSI codepage on .NET Framework,
                    // which corrupts UTF-8 feed content such as German umlauts.
                    client.Encoding = Encoding.UTF8;

                    var xml = await client.DownloadStringTaskAsync(url).ConfigureAwait(false);

                    if (ParseFeed(xml, url, target, preserveHtmlLines))
                    {
                        CacheFeedItems(url, target);
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to load RSS feed from {url}.", url);
            }

            return false;
        }

        private string FeedCachePath => string.IsNullOrWhiteSpace(_cacheDirectory)
            ? null
            : Path.Combine(_cacheDirectory, "feed-cache.json");

        private void LoadFeedCache()
        {
            var path = FeedCachePath;
            if (path == null || !File.Exists(path)) return;

            try
            {
                var json = File.ReadAllText(path, Encoding.UTF8);
                var cache = JsonConvert.DeserializeObject<Dictionary<string, List<RssItem>>>(json);

                if (cache == null) return;

                lock (_feedCacheLock)
                {
                    _feedCache.Clear();

                    foreach (var entry in cache)
                    {
                        if (entry.Value != null)
                        {
                            _feedCache[entry.Key] = entry.Value;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to load the feed cache.");
            }
        }

        private void SaveFeedCache()
        {
            var path = FeedCachePath;
            if (path == null) return;

            try
            {
                string json;
                lock (_feedCacheLock)
                {
                    json = JsonConvert.SerializeObject(_feedCache);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tempPath = path + ".tmp";
                File.WriteAllText(tempPath, json, new UTF8Encoding(false));

                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to save the feed cache.");
            }
        }

        private static RssItem CloneRssItem(RssItem item)
        {
            return new RssItem()
            {
                Title       = item.Title,
                Link        = item.Link,
                Published   = item.Published,
                PublishedAt = item.PublishedAt,
                Author      = item.Author,
                Description = item.Description
            };
        }

        private void CacheFeedItems(string url, List<RssItem> items)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            lock (_feedCacheLock)
            {
                _feedCache[url] = items.Select(CloneRssItem).ToList();
            }

            SaveFeedCache();
        }

        private void ApplyCachedFeed(string url, List<RssItem> target)
        {
            if (target.Count > 0 || string.IsNullOrWhiteSpace(url)) return;

            List<RssItem> cached;

            lock (_feedCacheLock)
            {
                if (!_feedCache.TryGetValue(url, out cached) || cached.Count == 0)
                {
                    return;
                }

                cached = cached.Select(CloneRssItem).ToList();
            }

            target.Clear();
            target.AddRange(cached);
            _feedsDirty = true;
        }

        private async Task LoadDailies()
        {
            if (_dailiesLoading) return;

            _dailiesLoading = true;
            _dailiesData = null;

            try
            {
                if (!Gw2ApiManager.HasSubtoken)
                {
                    _dailiesMessage = string.IsNullOrWhiteSpace(Gw2Mumble.PlayerCharacter.Name)
                        ? HomeTabStrings.DailiesNoTokenNoCharacter
                        : HomeTabStrings.DailiesNoToken;
                    _dailiesNeedsRetry = true;
                    return;
                }

                if (!Gw2ApiManager.HasPermissions(new[] { TokenPermission.Account, TokenPermission.Progression }))
                {
                    _dailiesMessage = HomeTabStrings.DailiesPermissionsMissing;
                    _dailiesNeedsRetry = true;
                    return;
                }

                try
                {
                    var json = await GetWizardsVaultJson(DailiesUrl).ConfigureAwait(false);
                    _dailiesData = ParseVaultData(json);
                    _dailiesMessage = string.Empty;
                    _dailiesNeedsRetry = false;
                    _dailiesLoaded = true;
                }
                catch (InvalidAccessTokenException)
                {
                    Logger.Warn("Wizard's Vault dailies request was rejected because Blish HUD's API token is invalid.");
                    _dailiesMessage = HomeTabStrings.DailiesInvalidToken;
                    _dailiesNeedsRetry = false;
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Failed to load Wizard's Vault dailies.");

                    if (!Gw2ApiManager.HasPermissions(new[] { TokenPermission.Account, TokenPermission.Progression }))
                    {
                        _dailiesMessage = HomeTabStrings.DailiesPermissionsMissing;
                    }
                    else
                    {
                        _dailiesMessage = HomeTabStrings.DailiesLoadFailed;
                    }

                    _dailiesNeedsRetry = true;
                }
            }
            finally
            {
                _dailiesLoading = false;
                _dailiesDirty = true;
            }
        }

        private async Task LoadWeeklies()
        {
            if (_weekliesLoading) return;

            _weekliesLoading = true;
            _weekliesData = null;

            try
            {
                if (!Gw2ApiManager.HasSubtoken)
                {
                    _weekliesMessage = string.IsNullOrWhiteSpace(Gw2Mumble.PlayerCharacter.Name)
                        ? HomeTabStrings.WeekliesNoTokenNoCharacter
                        : HomeTabStrings.WeekliesNoToken;
                    _weekliesNeedsRetry = true;
                    return;
                }

                if (!Gw2ApiManager.HasPermissions(new[] { TokenPermission.Account, TokenPermission.Progression }))
                {
                    _weekliesMessage = HomeTabStrings.WeekliesPermissionsMissing;
                    _weekliesNeedsRetry = true;
                    return;
                }

                try
                {
                    var json = await GetWizardsVaultJson(WeekliesUrl).ConfigureAwait(false);
                    _weekliesData = ParseVaultData(json);
                    _weekliesMessage = string.Empty;
                    _weekliesNeedsRetry = false;
                    _weekliesLoaded = true;
                }
                catch (InvalidAccessTokenException)
                {
                    Logger.Warn("Wizard's Vault weeklies request was rejected because Blish HUD's API token is invalid.");
                    _weekliesMessage = HomeTabStrings.WeekliesInvalidToken;
                    _weekliesNeedsRetry = false;
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Failed to load Wizard's Vault weeklies.");

                    if (!Gw2ApiManager.HasPermissions(new[] { TokenPermission.Account, TokenPermission.Progression }))
                    {
                        _weekliesMessage = HomeTabStrings.WeekliesPermissionsMissing;
                    }
                    else
                    {
                        _weekliesMessage = HomeTabStrings.WeekliesLoadFailed;
                    }

                    _weekliesNeedsRetry = true;
                }
            }
            finally
            {
                _weekliesLoading = false;
                _weekliesDirty = true;
            }
        }

        private SettingEntry<string>[] GetAssignmentSettings()
        {
            return new[] { _topLeftBlock, _topRightBlock, _bottomLeftBlock, _bottomRightBlock };
        }

        internal string GetAssignedBlockId(HomeTabQuadrant quadrant)
        {
            switch (quadrant)
            {
                case HomeTabQuadrant.TopLeft: return _topLeftBlock?.Value ?? NoneBlockId;
                case HomeTabQuadrant.TopRight: return _topRightBlock?.Value ?? NoneBlockId;
                case HomeTabQuadrant.BottomLeft: return _bottomLeftBlock?.Value ?? NoneBlockId;
                case HomeTabQuadrant.BottomRight: return _bottomRightBlock?.Value ?? NoneBlockId;
                default: return NoneBlockId;
            }
        }

        internal void SetAssignedBlockId(HomeTabQuadrant quadrant, string blockId)
        {
            var setting = GetAssignmentSetting(quadrant);
            if (setting == null) return;

            setting.Value = blockId ?? NoneBlockId;
        }

        internal void ResetAssignments()
        {
            _normalizingAssignments = true;

            try
            {
                _topLeftBlock.Value = LatestNewsBlockId;
                _topRightBlock.Value = DailiesBlockId;
                _bottomLeftBlock.Value = Gw2NewsBlockId;
                _bottomRightBlock.Value = BlishModulesBlockId;
                _leftColumnSplit.Value = 40;
                _rightColumnSplit.Value = 50;
            }
            finally
            {
                _normalizingAssignments = false;
            }

            AssignmentsChanged?.Invoke(this, EventArgs.Empty);
            _ = RefreshAssignmentsAsync();
        }

        internal int LeftColumnSplitPercent => _leftColumnSplit?.Value ?? 50;
        internal int RightColumnSplitPercent => _rightColumnSplit?.Value ?? 50;

        internal void SetLeftColumnSplit(int percent)
        {
            if (_leftColumnSplit != null && _leftColumnSplit.Value != percent)
            {
                _leftColumnSplit.Value = percent;
            }
        }

        internal void SetRightColumnSplit(int percent)
        {
            if (_rightColumnSplit != null && _rightColumnSplit.Value != percent)
            {
                _rightColumnSplit.Value = percent;
            }
        }

        private void OnColumnSplitChanged(object sender, ValueChangedEventArgs<int> e)
        {
            Overlay.QueueMainThreadUpdate(_ =>
            {
                if (_homeTabPanel != null)
                {
                    UpdateQuadrants(_homeTabPanel, _topLeftPanel, _topRightPanel, _bottomLeftPanel, _bottomRightPanel);
                }
            });
        }

        private SettingEntry<string> GetAssignmentSetting(HomeTabQuadrant quadrant)
        {
            switch (quadrant)
            {
                case HomeTabQuadrant.TopLeft: return _topLeftBlock;
                case HomeTabQuadrant.TopRight: return _topRightBlock;
                case HomeTabQuadrant.BottomLeft: return _bottomLeftBlock;
                case HomeTabQuadrant.BottomRight: return _bottomRightBlock;
                default: return null;
            }
        }

        private void OnAssignmentChanged(object sender, ValueChangedEventArgs<string> e)
        {
            if (_normalizingAssignments) return;

            NormalizeAssignments(sender as SettingEntry<string>, e.NewValue);
            AssignmentsChanged?.Invoke(this, EventArgs.Empty);
            _ = RefreshAssignmentsAsync();
        }

        private void NormalizeAssignments(SettingEntry<string> preferredSetting = null, string preferredValue = null)
        {
            _normalizingAssignments = true;

            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                if (preferredSetting != null && !string.IsNullOrWhiteSpace(preferredValue))
                {
                    seen.Add(preferredValue);
                }

                foreach (var setting in GetAssignmentSettings())
                {
                    if (setting == null
                     || setting == preferredSetting
                     || string.IsNullOrWhiteSpace(setting.Value))
                    {
                        continue;
                    }

                    if (!seen.Add(setting.Value))
                    {
                        setting.Value = NoneBlockId;
                    }
                }
            }
            finally
            {
                _normalizingAssignments = false;
            }
        }

        private async Task RefreshAssignmentsAsync()
        {
            int version = ++_refreshVersion;

            await EnsureAssignedBlockDataAsync().ConfigureAwait(false);

            if (version != _refreshVersion) return;

            Overlay.QueueMainThreadUpdate(_ =>
            {
                if (version == _refreshVersion)
                {
                    RebuildHomeTab();
                }
            });
        }

        private static DateTime GetNextFullHour(DateTime now)
        {
            return new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, now.Kind).AddHours(1);
        }

        private DateTime GetNextHourlyFeedRefreshTime(DateTime now)
        {
            return GetNextFullHour(now).AddSeconds(_refreshRandom.Next(0, HourlyRefreshMaxOffsetSeconds + 1));
        }

        private async Task RefreshFeedsHourlyAsync()
        {
            lock (_feedLoads)
            {
                _feedLoads.Clear();
            }

            lock (_failedFeeds)
            {
                _failedFeeds.Clear();
            }

            await RefreshAssignmentsAsync().ConfigureAwait(false);
        }

        private async Task EnsureAssignedBlockDataAsync()
        {
            var assigned = new HashSet<string>(
                GetAssignmentSettings().Where(setting => setting != null).Select(setting => setting.Value),
                StringComparer.OrdinalIgnoreCase);

            var tasks = new List<Task>();

            if (assigned.Contains(LatestNewsBlockId) || assigned.Contains(Gw2NewsBlockId))
            {
                var url = GetGuildWarsFeedUrl();
                ApplyCachedFeed(url, _guildWarsNews);
                tasks.Add(EnsureFeedLoadedAsync(url, _guildWarsNews));
            }

            if (assigned.Contains(LatestGameUpdateBlockId))
            {
                var url = GetGameUpdatesFeedUrl();
                ApplyCachedFeed(url, _gameUpdates);
                tasks.Add(EnsureFeedLoadedAsync(url, _gameUpdates, preserveHtmlLines: true));
            }

            if (assigned.Contains(ModuleUpdatesBlockId) || assigned.Contains(BlishModulesBlockId))
            {
                ApplyCachedFeed(ModuleUpdatesFeedUrl, _moduleUpdates);
                tasks.Add(EnsureFeedLoadedAsync(ModuleUpdatesFeedUrl, _moduleUpdates));
            }

            if (assigned.Contains(NewModulesBlockId) || assigned.Contains(BlishModulesBlockId))
            {
                ApplyCachedFeed(NewModulesFeedUrl, _newModules);
                tasks.Add(EnsureFeedLoadedAsync(NewModulesFeedUrl, _newModules));
            }

            if (assigned.Contains(UpcomingEventsBlockId))
            {
                var url = GetUpcomingEventsFeedUrl();
                ApplyCachedFeed(url, _upcomingEvents);
                tasks.Add(EnsureFeedLoadedAsync(url, _upcomingEvents));
            }

            if (assigned.Contains(DailiesBlockId))
            {
                tasks.Add(EnsureDailiesLoadedAsync());
            }

            if (assigned.Contains(WeekliesBlockId))
            {
                tasks.Add(EnsureWeekliesLoadedAsync());
            }

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        private async Task EnsureFeedLoadedAsync(string url, List<RssItem> target, bool preserveHtmlLines = false)
        {
            Task<bool> loadTask;

            lock (_feedLoads)
            {
                if (!_feedLoads.TryGetValue(url, out loadTask))
                {
                    loadTask = LoadFeed(url, target, preserveHtmlLines);
                    _feedLoads[url] = loadTask;
                }
            }

            bool success = await loadTask.ConfigureAwait(false);

            lock (_failedFeeds)
            {
                if (success)
                {
                    _failedFeeds.Remove(url);
                }
                else
                {
                    _failedFeeds.Add(url);
                }
            }

            if (!success)
            {
                lock (_feedLoads)
                {
                    if (_feedLoads.TryGetValue(url, out var currentTask) && ReferenceEquals(currentTask, loadTask))
                    {
                        _feedLoads.Remove(url);
                    }
                }
            }

            _feedsDirty = true;
        }

        private bool HasFailedFeed(string url)
        {
            lock (_failedFeeds)
            {
                return _failedFeeds.Contains(url);
            }
        }

        private Task EnsureDailiesLoadedAsync()
        {
            if (_dailiesLoaded || _dailiesLoading) return Task.CompletedTask;

            return LoadDailies();
        }

        private Task EnsureWeekliesLoadedAsync()
        {
            if (_weekliesLoaded || _weekliesLoading) return Task.CompletedTask;

            return LoadWeeklies();
        }

        internal bool IsBlockAssigned(string blockId)
        {
            return GetAssignmentSettings()
                  .Any(setting => setting != null && string.Equals(setting.Value, blockId, StringComparison.OrdinalIgnoreCase));
        }

        private static string GetGuildWarsFeedUrl()
        {
            switch (Overlay.UserLocale.Value)
            {
                case Locale.German: return "https://www.guildwars2.com/de/feed/";
                case Locale.French: return "https://www.guildwars2.com/fr/feed/";
                case Locale.Spanish: return "https://www.guildwars2.com/es/feed/";
                default: return GuildWarsFeedUrl;
            }
        }

        private static string GetGameUpdatesFeedUrl()
        {
            switch (Overlay.UserLocale.Value)
            {
                case Locale.German: return "https://de-forum.guildwars2.com/forum/24-update-notes-zum-spiel.xml/";
                case Locale.French: return "https://fr-forum.guildwars2.com/forum/24-notes-de-mise-a-jour-du-jeu.xml/";
                case Locale.Spanish: return "https://es-forum.guildwars2.com/forum/5-notas-de-actualizacion-del-juego.xml/";
                default: return GameUpdatesFeedUrl;
            }
        }

        private static string GetUpcomingEventsFeedUrl()
        {
            switch (Overlay.UserLocale.Value)
            {
                case Locale.German: return "https://de-forum.guildwars2.com/events.xml/";
                case Locale.French: return "https://fr-forum.guildwars2.com/events.xml/";
                case Locale.Spanish: return "https://es-forum.guildwars2.com/events.xml/";
                default: return UpcomingEventsFeedUrl;
            }
        }

        private static string GetApiLanguageCode()
        {
            switch (Overlay.UserLocale.Value)
            {
                case Locale.German: return "de";
                case Locale.French: return "fr";
                case Locale.Spanish: return "es";
                default: return "en";
            }
        }

        internal IReadOnlyList<IHomeTabBlock> GetAvailableBlocks()
        {
            var blocks = new List<IHomeTabBlock>()
            {
                new HomeTabBlock(LatestNewsBlockId, HomeTabStrings.LatestNews, CreateLatestNewsContent),
                new HomeTabBlock(LatestGameUpdateBlockId, HomeTabStrings.LatestGameUpdate, CreateLatestGameUpdateContent),
                new HomeTabBlock(Gw2NewsBlockId, HomeTabStrings.Gw2News, CreateGw2NewsContent),
                new HomeTabBlock(DailiesBlockId, HomeTabStrings.Dailies, CreateDailiesContent),
                new HomeTabBlock(WeekliesBlockId, HomeTabStrings.Weeklies, CreateWeekliesContent),
                new HomeTabBlock(ModuleUpdatesBlockId, HomeTabStrings.ModuleUpdates, CreateModuleUpdatesContent),
                new HomeTabBlock(NewModulesBlockId, HomeTabStrings.NewModules, CreateNewModulesContent),
                new HomeTabBlock(BlishModulesBlockId, HomeTabStrings.BlishModules, CreateBlishModulesContent),
                new HomeTabBlock(UpcomingEventsBlockId, HomeTabStrings.UpcomingEvents, CreateUpcomingEventsContent)
            };

            try
            {
                foreach (var externalBlock in HomeTabBlockRegistry.GetBlocks())
                {
                    if (blocks.All(block => !string.Equals(block.Id, externalBlock.Id, StringComparison.OrdinalIgnoreCase)))
                    {
                        blocks.Add(externalBlock);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to read external Home Tab blocks.");
            }

            return blocks.OrderBy(block => block.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void OnRegistryBlocksChanged(object sender, EventArgs e)
        {
            Overlay.QueueMainThreadUpdate(_ =>
            {
                BlocksChanged?.Invoke(this, EventArgs.Empty);
                RebuildHomeTab();
            });
        }

        private static string GetFeedPageUrl(string feedUrl)
        {
            if (string.IsNullOrWhiteSpace(feedUrl)) return feedUrl;
            return Regex.Replace(feedUrl, @"\.xml(?=/|$)", string.Empty, RegexOptions.IgnoreCase);
        }

        private Control CreateLatestNewsContent()
        {
            var item = _guildWarsNews.OrderByDescending(entry => entry.PublishedAt).FirstOrDefault();
            var url = GetGuildWarsFeedUrl();

            if (item == null && HasFailedFeed(url))
            {
                return CreateMessageContent(HomeTabStrings.FeedBotCheck, GetFeedPageUrl(url));
            }

            var root = new Panel();
            BuildFeaturedNews(root, item, HomeTabStrings.NoNewsAvailable);
            return root;
        }

        private Control CreateLatestGameUpdateContent()
        {
            var item = _gameUpdates.OrderByDescending(entry => entry.PublishedAt).FirstOrDefault();
            var url = GetGameUpdatesFeedUrl();

            if (item == null && HasFailedFeed(url))
            {
                return CreateMessageContent(HomeTabStrings.FeedBotCheck, GetFeedPageUrl(url));
            }

            var root = new Panel();
            BuildFeaturedNews(root, item, HomeTabStrings.NoGameUpdatesAvailable, 6);
            return root;
        }

        private Control CreateGw2NewsContent()
        {
            return CreateFeedMenuContent(_guildWarsNews, GetGuildWarsFeedUrl());
        }

        private Control CreateDailiesContent()
        {
            var root = new Panel();
            _dailiesPanel = root;
            BuildVaultView(root, _dailiesData, _dailiesMessage, HomeTabStrings.DailyMeta, HomeTabStrings.DailiesNoObjectives);
            _dailiesDirty = false;
            return root;
        }

        private Control CreateWeekliesContent()
        {
            var root = new Panel();
            _weekliesPanel = root;
            BuildVaultView(root, _weekliesData, _weekliesMessage, HomeTabStrings.WeeklyMeta, HomeTabStrings.WeekliesNoObjectives);
            _weekliesDirty = false;
            return root;
        }

        private Control CreateModuleUpdatesContent()
        {
            return CreateFeedMenuContent(_moduleUpdates, ModuleUpdatesFeedUrl);
        }

        private Control CreateNewModulesContent()
        {
            return CreateFeedMenuContent(_newModules, NewModulesFeedUrl);
        }

        private Control CreateBlishModulesContent()
        {
            var root = new Panel();
            var tabStrip = new FlowPanel()
            {
                Parent              = root,
                Location            = Point.Zero,
                WidthSizingMode     = SizingMode.Fill,
                Height              = ModuleTabStripHeight,
                FlowDirection       = ControlFlowDirection.SingleLeftToRight,
                ControlPadding      = new Vector2(4, 0),
                OuterControlPadding = new Vector2(8, 4)
            };

            var moduleUpdatesTab = CreateModuleTab(tabStrip, HomeTabStrings.ModuleUpdates);
            var newModulesTab = CreateModuleTab(tabStrip, HomeTabStrings.NewModules);

            var contentPanel = new Panel()
            {
                Parent           = root,
                Location         = new Point(0, ModuleTabStripHeight),
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            var moduleUpdatesContent = CreateFeedMenuContent(_moduleUpdates, ModuleUpdatesFeedUrl);
            moduleUpdatesContent.Parent           = contentPanel;
            moduleUpdatesContent.Location         = Point.Zero;
            moduleUpdatesContent.WidthSizingMode  = SizingMode.Fill;
            moduleUpdatesContent.HeightSizingMode = SizingMode.Fill;

            var newModulesContent = CreateFeedMenuContent(_newModules, NewModulesFeedUrl);
            newModulesContent.Parent           = contentPanel;
            newModulesContent.Location         = Point.Zero;
            newModulesContent.WidthSizingMode  = SizingMode.Fill;
            newModulesContent.HeightSizingMode = SizingMode.Fill;
            newModulesContent.Visible          = false;

            newModulesTab.Click += (sender, args) =>
            {
                _blishModulesShowNewModules = true;
                SelectBlishModulesTab(newModulesTab, newModulesContent, moduleUpdatesTab, moduleUpdatesContent);
            };

            moduleUpdatesTab.Click += (sender, args) =>
            {
                _blishModulesShowNewModules = false;
                SelectBlishModulesTab(moduleUpdatesTab, moduleUpdatesContent, newModulesTab, newModulesContent);
            };

            if (_blishModulesShowNewModules)
            {
                SelectBlishModulesTab(newModulesTab, newModulesContent, moduleUpdatesTab, moduleUpdatesContent);
            }
            else
            {
                SelectBlishModulesTab(moduleUpdatesTab, moduleUpdatesContent, newModulesTab, newModulesContent);
            }

            return root;
        }

        private static Label CreateModuleTab(FlowPanel tabStrip, string text)
        {
            int textWidth = (int)Math.Ceiling(Content.DefaultFont14.MeasureString(text).Width);
            int width = Math.Max(110, textWidth + 24);

            return new Label()
            {
                Parent          = tabStrip,
                Text            = text,
                Font            = Content.DefaultFont14,
                Size            = new Point(width, StandardButton.STANDARD_CONTROL_HEIGHT),
                TextColor       = Color.LightGray,
                BackgroundColor = Color.Transparent
            };
        }

        private static void SelectBlishModulesTab(Label selectedTab, Panel selectedPanel, Label otherTab, Panel otherPanel)
        {
            selectedTab.BackgroundColor = ActiveTabColor;
            selectedTab.TextColor       = Color.White;
            otherTab.BackgroundColor    = Color.Transparent;
            otherTab.TextColor          = Color.LightGray;

            selectedPanel.Visible = true;
            otherPanel.Visible    = false;
        }

        private Control CreateUpcomingEventsContent()
        {
            return CreateFeedMenuContent(_upcomingEvents, GetUpcomingEventsFeedUrl());
        }

        private Panel CreateFeedMenuContent(List<RssItem> items, string url)
        {
            if (items.Count == 0 && HasFailedFeed(url))
            {
                return CreateMessageContent(HomeTabStrings.FeedBotCheck, GetFeedPageUrl(url));
            }

            var root = new Panel();
            BuildFeedMenu(root, items);
            return root;
        }

        private static Panel CreateMessageContent(string message, string linkUrl = null)
        {
            var root = new Panel();
            var scrollPanel = new Panel()
            {
                Parent           = root,
                Location         = Point.Zero,
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            scrollPanel.CanScroll = true;

            var label = new Label()
            {
                Parent         = scrollPanel,
                Text           = message,
                Font           = Content.DefaultFont16,
                TextColor      = Color.White,
                WrapText       = true,
                AutoSizeWidth  = false,
                AutoSizeHeight = true
            };

            Label linkLabel = null;

            if (!string.IsNullOrWhiteSpace(linkUrl))
            {
                linkLabel = new Label()
                {
                    Parent           = scrollPanel,
                    Text             = linkUrl,
                    Font             = Content.DefaultFont14,
                    TextColor        = new Color(120, 200, 230),
                    WrapText         = true,
                    AutoSizeWidth    = false,
                    AutoSizeHeight   = true,
                    BasicTooltipText = HomeTabStrings.OpenInBrowser
                };

                linkLabel.Click += (sender, args) => OpenLink(linkUrl);
            }

            void LayoutMessage()
            {
                int width = GetPaddedContentWidth(root);
                var wrapped = WrapTextForWidth(label, message, width);

                label.WrapText = false;
                if (label.Text != wrapped)
                {
                    label.Text = wrapped;
                }

                if (label.Width != width)
                {
                    label.Width = width;
                }

                RefreshWrappedLabel(label);
                label.Location = new Point(10, 10);

                if (linkLabel == null) return;

                var wrappedLink = WrapTextForWidth(linkLabel, linkUrl, width);
                linkLabel.WrapText = false;
                if (linkLabel.Text != wrappedLink)
                {
                    linkLabel.Text = wrappedLink;
                }

                if (linkLabel.Width != width)
                {
                    linkLabel.Width = width;
                }

                RefreshWrappedLabel(linkLabel);
                linkLabel.Location = new Point(10, label.Bottom + 8);
            }

            scrollPanel.Resized += (sender, args) => LayoutMessage();
            root.Resized += (sender, args) => LayoutMessage();
            scrollPanel.ContentResized += (sender, args) => LayoutMessage();
            LayoutMessage();

            return root;
        }

        private sealed class HomeTabBlock : IHomeTabBlock
        {
            private readonly Func<Control> _createContent;

            public string Id { get; }
            public string DisplayName { get; }

            public HomeTabBlock(string id, string displayName, Func<Control> createContent)
            {
                Id = id;
                DisplayName = displayName;
                _createContent = createContent;
            }

            public Control CreateContent()
            {
                return _createContent();
            }
        }

        private async Task<string> GetWizardsVaultJson(string url)
        {
            // Use the Gw2Sharp client supplied by Blish HUD. The module never
            // reads the user's API key; Blish HUD attaches its managed subtoken.
            var managedConnection = GetNonPublicMemberValue(Gw2ApiManager, "_connection") as ManagedConnection;
            var connection = managedConnection?.Connection;

            if (connection == null)
            {
                throw new InvalidOperationException("Could not access Blish HUD's managed GW2 API connection.");
            }

            if (_rawApiClient == null)
            {
                _rawApiClient = new Gw2Client(connection);
            }

            var requestHeaders = new Dictionary<string, string>();

            if (!string.IsNullOrWhiteSpace(connection.AccessToken))
            {
                requestHeaders["Authorization"] = $"Bearer {connection.AccessToken}";
            }

            var request = new WebApiRequest(
                new Uri($"{url}?lang={GetApiLanguageCode()}"),
                connection,
                _rawApiClient,
                requestHeaders);
            var response = await request.ExecuteAsync<JsonElement>().ConfigureAwait(false);

            return response.Content.GetRawText();
        }

        private VaultData ParseVaultData(string json)
        {
            var root = JObject.Parse(json);
            var data = new VaultData()
            {
                MetaProgressCurrent  = root.Value<int?>("meta_progress_current") ?? 0,
                MetaProgressComplete = root.Value<int?>("meta_progress_complete") ?? 0,
                MetaRewardAstral     = root.Value<int?>("meta_reward_astral") ?? 0,
                MetaRewardClaimed    = root.Value<bool?>("meta_reward_claimed") ?? false
            };

            if (root["objectives"] is JArray objectives)
            {
                foreach (var objective in objectives)
                {
                    data.Objectives.Add(new VaultObjective()
                    {
                        Id               = objective.Value<int?>("id") ?? 0,
                        Title            = objective.Value<string>("title") ?? HomeTabStrings.ObjectiveFallback,
                        Track            = objective.Value<string>("track"),
                        Acclaim          = objective.Value<int?>("acclaim") ?? 0,
                        ProgressCurrent  = objective.Value<int?>("progress_current") ?? 0,
                        ProgressComplete = objective.Value<int?>("progress_complete") ?? 0,
                        Claimed          = objective.Value<bool?>("claimed") ?? false
                    });
                }
            }

            return data;
        }

        protected override void OnModuleLoaded(EventArgs e)
        {
            _moduleTab = Overlay.BlishHudWindow.AddTab(
                TabName,
                _homeIcon,
                () => new StaticPanelView(HomeTabView(Overlay.BlishHudWindow)),
                int.MinValue);

            SelectModuleTab();
            ClearSettingsMenuSelection();

            _nextHourlyFeedRefresh = GetNextHourlyFeedRefreshTime(DateTime.Now);

            Gw2ApiManager.SubtokenUpdated += OnSubtokenUpdated;
            HomeTabBlockRegistry.BlocksChanged += OnRegistryBlocksChanged;
            Overlay.UserLocaleChanged += OnUserLocaleChanged;

            // Base handler must be called
            base.OnModuleLoaded(e);
        }

        private void OnSubtokenUpdated(object sender, ValueEventArgs<IEnumerable<TokenPermission>> e)
        {
            _dailiesNeedsRetry = true;
            _nextDailiesAttempt = DateTime.MinValue;
            _weekliesNeedsRetry = true;
            _nextWeekliesAttempt = DateTime.MinValue;
        }

        private void OnUserLocaleChanged(object sender, ValueEventArgs<CultureInfo> e)
        {
            if (_moduleTab != null)
            {
                _moduleTab.Name = HomeTabStrings.TabName;
            }

            lock (_feedLoads)
            {
                _feedLoads.Clear();
            }

            lock (_failedFeeds)
            {
                _failedFeeds.Clear();
            }

            _guildWarsNews.Clear();
            _gameUpdates.Clear();
            _upcomingEvents.Clear();

            _dailiesData = null;
            _dailiesLoaded = false;
            _dailiesNeedsRetry = IsBlockAssigned(DailiesBlockId);
            _dailiesMessage = string.Empty;

            _weekliesData = null;
            _weekliesLoaded = false;
            _weekliesNeedsRetry = IsBlockAssigned(WeekliesBlockId);
            _weekliesMessage = string.Empty;

            _ = RefreshAssignmentsAsync();
        }

        private void SelectModuleTab()
        {
            if (_moduleTab == null) return;

            // Blish HUD does not expose the tab collection, only SelectedTabIndex.
            // Read the private list so we can select our tab without assuming it is index 0.
            if (GetNonPublicMemberValue(Overlay.BlishHudWindow, "_tabs") is IList tabs)
            {
                var index = tabs.IndexOf(_moduleTab);
                if (index >= 0)
                {
                    Overlay.BlishHudWindow.SelectedTabIndex = index;
                    return;
                }
            }

            // Fallback for Blish HUD versions where the private field changes.
            Overlay.BlishHudWindow.SelectedTabIndex = 0;
        }

        private static object GetNonPublicMemberValue(object instance, string memberName)
        {
            if (instance == null) return null;

            try
            {
                for (var type = instance.GetType(); type != null; type = type.BaseType)
                {
                    var field = type.GetField(memberName, BindingFlags.Instance | BindingFlags.NonPublic);
                    if (field != null)
                    {
                        return field.GetValue(instance);
                    }

                    var property = type.GetProperty(
                        memberName,
                        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

                    if (property != null)
                    {
                        return property.GetValue(instance);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Could not read {member} from {type}.", memberName, instance.GetType().FullName);
            }

            return null;
        }

        private void ClearSettingsMenuSelection()
        {
            try
            {
                // Selecting Home at startup unloads the initial Settings view. Blish keeps
                // the shared settings menu items, including their Selected state, so the
                // About item would otherwise not rebuild its view when Settings is reopened.
                foreach (var menuItem in Overlay.SettingsTab.GetSettingMenus())
                {
                    menuItem.Deselect();

                    foreach (var child in menuItem.GetDescendants().OfType<MenuItem>())
                    {
                        child.Deselect();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Failed to clear the settings menu selection.");
            }
        }

        private static bool ParseFeed(string xml, string url, List<RssItem> target, bool preserveHtmlLines = false)
        {
            var channel = XDocument.Parse(xml)?.Root?.Element("channel");
            if (channel == null)
            {
                Logger.Warn("RSS feed from {url} did not contain a channel.", url);
                return false;
            }

            target.Clear();
            target.AddRange(channel.Elements("item").Select(item =>
            {
                var published = ElementValue(item, "pubDate");
                DateTimeOffset.TryParse(published, CultureInfo.InvariantCulture, DateTimeStyles.None, out var publishedAt);

                return new RssItem()
                {
                    Title       = ElementValue(item, "title"),
                    Link        = ElementValue(item, "link"),
                    Published   = publishedAt != default(DateTimeOffset)
                        ? publishedAt.Date.ToString("d", CultureInfo.CurrentUICulture)
                        : published,
                    PublishedAt = publishedAt,
                    Author      = ElementValue(item, DcNamespace + "creator"),
                    Description = preserveHtmlLines
                        ? ToPlainTextWithLineBreaks(ElementValue(item, "description"))
                        : ToPlainText(ElementValue(item, "description"))
                };
            }));

            return true;
        }

        private static string ElementValue(XElement parent, XName name)
        {
            return parent.Element(name)?.Value.Trim() ?? string.Empty;
        }

        private static string ToPlainText(string html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;

            var text = WebUtility.HtmlDecode(html);
            text = HtmlTagRegex.Replace(text, string.Empty);
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');

            return text.Trim();
        }

        private static string ToPlainTextWithLineBreaks(string html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;

            var text = WebUtility.HtmlDecode(html);
            text = HtmlBreakRegex.Replace(text, "\n");
            text = HtmlTagRegex.Replace(text, string.Empty);
            text = text.Replace("\r\n", "\n").Replace('\r', '\n').Replace('\u00A0', ' ');

            var lines = text
                .Split('\n')
                .Select(line => HtmlWhitespaceRegex.Replace(line, " ").Trim())
                .Where(line => line.Length > 0);

            var result = string.Join("\n", lines);

            // Keep the preview bounded; the UI crops the wrapped result to six lines.
            return result.Length <= 2000 ? result : result.Substring(0, 2000).TrimEnd();
        }

        private Panel HomeTabView(WindowBase wndw)
        {
            var parentPanel = new Panel()
            {
                CanScroll = false,
                Size      = wndw.ContentRegion.Size
            };

            _homeTabPanel = parentPanel;
            parentPanel.Resized += HomeTabOnResized;

            BuildQuadrants(parentPanel);

            return parentPanel;
        }

        private void HomeTabOnResized(object sender, ResizedEventArgs e)
        {
            UpdateQuadrants(_homeTabPanel, _topLeftPanel, _topRightPanel, _bottomLeftPanel, _bottomRightPanel);
        }

        private void RebuildHomeTab()
        {
            if (_homeTabPanel == null) return;

            _homeTabPanel.ClearChildren();
            BuildQuadrants(_homeTabPanel);
        }

        private void BuildQuadrants(Panel parent)
        {
            _dailiesPanel = null;
            _weekliesPanel = null;

            _topLeftPanel = new Panel() { Parent = parent };
            _topRightPanel = new Panel() { Parent = parent };
            _bottomLeftPanel = new Panel() { Parent = parent };
            _bottomRightPanel = new Panel() { Parent = parent };
            _sidebarPanel = new Panel()
            {
                Parent          = parent,
                BackgroundColor = ActiveTabColor
            };

            var settingsButton = new IconButton(SettingsIconTexture, SettingsIconHoverTexture, OpenModuleSettings)
            {
                Parent           = _sidebarPanel,
                Width            = 28,
                Height           = 28,
                BasicTooltipText = HomeTabStrings.ModuleSettings
            };

            Action layoutSettingsButton = () =>
            {
                settingsButton.Location = new Point(
                    Math.Max(0, (_sidebarPanel.Width - settingsButton.Width) / 2),
                    Math.Max(0, _sidebarPanel.Height - settingsButton.Height - 4));
            };

            _sidebarPanel.Resized += (sender, args) => layoutSettingsButton();

            UpdateQuadrants(parent, _topLeftPanel, _topRightPanel, _bottomLeftPanel, _bottomRightPanel);
            layoutSettingsButton();

            var blocks = GetAvailableBlocks()
                         .GroupBy(block => block.Id, StringComparer.OrdinalIgnoreCase)
                         .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            BuildQuadrant(_topLeftPanel, GetAssignedBlockId(HomeTabQuadrant.TopLeft), blocks);
            BuildQuadrant(_topRightPanel, GetAssignedBlockId(HomeTabQuadrant.TopRight), blocks);
            BuildQuadrant(_bottomLeftPanel, GetAssignedBlockId(HomeTabQuadrant.BottomLeft), blocks);
            BuildQuadrant(_bottomRightPanel, GetAssignedBlockId(HomeTabQuadrant.BottomRight), blocks);
        }

        private void BuildQuadrant(Panel quadrant, string blockId, IDictionary<string, IHomeTabBlock> blocks)
        {
            if (string.IsNullOrWhiteSpace(blockId)) return;

            IHomeTabBlock block = null;
            blocks.TryGetValue(blockId, out block);

            string headerText = block?.DisplayName ?? HomeTabStrings.UnavailableBlock;
            var header = CreateBlockHeader(quadrant, headerText, blockId);

            var contentPanel = new Panel()
            {
                Parent           = quadrant,
                Location         = new Point(0, HeadingHeight),
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            Control content;

            if (block == null)
            {
                content = CreateMessageContent(HomeTabStrings.UnavailableBlockMessage);
            }
            else
            {
                try
                {
                    content = block.CreateContent();
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Home Tab block {blockId} failed to create its content.", blockId);
                    content = CreateMessageContent(HomeTabStrings.BlockFailedMessage);
                }
            }

            if (content == null)
            {
                content = CreateMessageContent(HomeTabStrings.BlockNoContentMessage);
            }

            content.Parent   = contentPanel;
            content.Location = Point.Zero;
            content.Size     = new Point(contentPanel.Width, contentPanel.Height);

            if (content is Container container)
            {
                container.WidthSizingMode  = SizingMode.Fill;
                container.HeightSizingMode = SizingMode.Fill;
            }

            contentPanel.Resized += (sender, args) =>
            {
                if (content.Parent != null)
                {
                    content.Size = new Point(contentPanel.Width, contentPanel.Height);
                }
            };
        }

        private Panel CreateBlockHeader(Panel quadrant, string title, string blockId)
        {
            var header = new Panel()
            {
                Parent          = quadrant,
                Location        = Point.Zero,
                WidthSizingMode = SizingMode.Fill,
                Height          = HeadingHeight,
                BackgroundColor = ActiveTabColor
            };

            new Label()
            {
                Parent         = header,
                Location       = new Point(10, 5),
                Text           = title,
                Font           = Content.GetFont(ContentService.FontFace.Menomonia, ContentService.FontSize.Size24, ContentService.FontStyle.Regular),
                TextColor      = Color.White,
                AutoSizeWidth  = true,
                AutoSizeHeight = true
            };

            var refreshButton = new IconButton(RefreshIconTexture, RefreshIconHoverTexture, () => _ = RefreshBlockAsync(blockId))
            {
                Parent           = header,
                Width            = 28,
                Height           = 28,
                BasicTooltipText = HomeTabStrings.Refresh
            };

            Action layoutRefreshButton = () =>
            {
                refreshButton.Location = new Point(
                    Math.Max(0, header.Width - refreshButton.Width - 8),
                    (HeadingHeight - refreshButton.Height) / 2);
            };

            header.Resized += (sender, args) => layoutRefreshButton();
            layoutRefreshButton();

            return header;
        }

        private sealed class IconButton : Control
        {
            private const int IconSize = 22;

            private readonly Action _onClick;
            private readonly AsyncTexture2D _texture;
            private readonly AsyncTexture2D _hoverTexture;

            public IconButton(AsyncTexture2D texture, AsyncTexture2D hoverTexture, Action onClick)
            {
                _texture = texture;
                _hoverTexture = hoverTexture;
                _onClick = onClick;
            }

            protected override void OnClick(MouseEventArgs e)
            {
                base.OnClick(e);
                _onClick?.Invoke();
            }

            protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
            {
                if (MouseOver)
                {
                    spriteBatch.DrawOnCtrl(this, ContentService.Textures.Pixel, bounds, new Color(255, 255, 255) * 0.12f);
                }

                var texture = (MouseOver ? _hoverTexture : _texture)?.Texture;
                if (texture == null) return;

                int size = Math.Min(IconSize, Math.Min(bounds.Width, bounds.Height));
                var iconBounds = new Rectangle(
                    bounds.X + (bounds.Width - size) / 2,
                    bounds.Y + (bounds.Height - size) / 2,
                    size,
                    size);
                spriteBatch.DrawOnCtrl(this, texture, iconBounds);
            }
        }

        private void OpenModuleSettings()
        {
            try
            {
                var window = Overlay?.BlishHudWindow;
                if (window == null) return;

                if (GetNonPublicMemberValue(window, "_tabs") is IList tabs)
                {
                    WindowTab settingsTab = tabs.OfType<WindowTab>()
                                                .FirstOrDefault(tab => tab.Priority == int.MaxValue - 10)
                                            ?? tabs.OfType<WindowTab>().LastOrDefault();

                    if (settingsTab != null)
                    {
                        window.SelectedTabIndex = tabs.IndexOf(settingsTab);
                    }
                }

                int attempts = 0;

                void TrySelectModuleSettings()
                {
                    if (SelectModuleSettingsMenuItem() || ++attempts >= 20) return;

                    Overlay.QueueMainThreadUpdate(_ => TrySelectModuleSettings());
                }

                Overlay.QueueMainThreadUpdate(_ => TrySelectModuleSettings());
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Failed to open the Home Tab module settings.");
            }
        }

        private bool SelectModuleSettingsMenuItem()
        {
            try
            {
                var window = Overlay?.BlishHudWindow;
                var activeViewContainer = GetNonPublicMemberValue(window, "_activeViewContainer") as ViewContainer;

                if (!(activeViewContainer?.CurrentView is SettingsMenuView settingsMenuView))
                {
                    return false;
                }

                var settingViewContainer = GetNonPublicMemberValue(settingsMenuView, "_settingViewContainer") as ViewContainer;
                if (settingViewContainer?.CurrentView is ManageModuleView)
                {
                    return true;
                }

                var moduleName = ModuleParameters?.Manifest?.Name;
                if (string.IsNullOrWhiteSpace(moduleName)) return false;

                foreach (var menuItem in Overlay.SettingsTab.GetSettingMenus())
                {
                    if (menuItem == null) continue;

                    var match = new[] { menuItem }
                        .Concat(menuItem.GetDescendants().OfType<MenuItem>())
                        .FirstOrDefault(item => string.Equals(item.Text, moduleName, StringComparison.OrdinalIgnoreCase));

                    if (match == null) continue;

                    match.Deselect();
                    match.Select();

                    settingViewContainer = GetNonPublicMemberValue(settingsMenuView, "_settingViewContainer") as ViewContainer;
                    return settingViewContainer?.CurrentView is ManageModuleView;
                }
            }
            catch (Exception ex)
            {
                Logger.Debug(ex, "Failed to select the Home Tab module settings menu item.");
            }

            return false;
        }

        private async Task RefreshFeedAsync(string url, List<RssItem> target, bool preserveHtmlLines = false)
        {
            lock (_feedLoads)
            {
                _feedLoads.Remove(url);
            }

            lock (_failedFeeds)
            {
                _failedFeeds.Remove(url);
            }

            await EnsureFeedLoadedAsync(url, target, preserveHtmlLines).ConfigureAwait(false);
        }

        private async Task RefreshBlockAsync(string blockId)
        {
            switch (blockId)
            {
                case LatestNewsBlockId:
                case Gw2NewsBlockId:
                    await RefreshFeedAsync(GetGuildWarsFeedUrl(), _guildWarsNews).ConfigureAwait(false);
                    break;
                case LatestGameUpdateBlockId:
                    await RefreshFeedAsync(GetGameUpdatesFeedUrl(), _gameUpdates, preserveHtmlLines: true).ConfigureAwait(false);
                    break;
                case ModuleUpdatesBlockId:
                    await RefreshFeedAsync(ModuleUpdatesFeedUrl, _moduleUpdates).ConfigureAwait(false);
                    break;
                case NewModulesBlockId:
                    await RefreshFeedAsync(NewModulesFeedUrl, _newModules).ConfigureAwait(false);
                    break;
                case BlishModulesBlockId:
                    await Task.WhenAll(
                        RefreshFeedAsync(ModuleUpdatesFeedUrl, _moduleUpdates),
                        RefreshFeedAsync(NewModulesFeedUrl, _newModules)).ConfigureAwait(false);
                    break;
                case UpcomingEventsBlockId:
                    await RefreshFeedAsync(GetUpcomingEventsFeedUrl(), _upcomingEvents).ConfigureAwait(false);
                    break;
                case DailiesBlockId:
                    _dailiesLoaded = false;
                    _dailiesNeedsRetry = false;
                    _dailiesMessage = string.Empty;
                    await LoadDailies().ConfigureAwait(false);
                    break;
                case WeekliesBlockId:
                    _weekliesLoaded = false;
                    _weekliesNeedsRetry = false;
                    _weekliesMessage = string.Empty;
                    await LoadWeeklies().ConfigureAwait(false);
                    break;
                default:
                    Overlay.QueueMainThreadUpdate(_ => RebuildHomeTab());
                    break;
            }
        }

        private void UpdateQuadrants(Panel parent, Panel topLeft, Panel topRight, Panel bottomLeft, Panel bottomRight)
        {
            var width  = parent.Width;
            var height = parent.Height;
            var sidebarWidth = Math.Min(SidebarWidth, Math.Max(0, width));
            var sidebarX = Math.Max(0, width - sidebarWidth);
            var quadrantsWidth = Math.Max(0, width - sidebarWidth - (width - sidebarWidth > SidebarGap ? SidebarGap : 0));
            var columnWidth = Math.Max(0, (quadrantsWidth - QuadrantGap) / 2);
            var rightColumnX = columnWidth + QuadrantGap;
            var rightColumnWidth = Math.Max(0, quadrantsWidth - rightColumnX);

            var leftTopPercent  = MathHelper.Clamp(LeftColumnSplitPercent, 10, 90) / 100f;
            var rightTopPercent = MathHelper.Clamp(RightColumnSplitPercent, 10, 90) / 100f;

            var leftTopHeight  = Math.Max(0, (int)Math.Round((height - QuadrantGap) * leftTopPercent));
            var leftBottomY    = leftTopHeight + QuadrantGap;
            var leftBottomHeight = Math.Max(0, height - leftBottomY);

            var rightTopHeight = Math.Max(0, (int)Math.Round((height - QuadrantGap) * rightTopPercent));
            var rightBottomY   = rightTopHeight + QuadrantGap;
            var rightBottomHeight = Math.Max(0, height - rightBottomY);

            topLeft.Location = Point.Zero;
            topLeft.Size     = new Point(columnWidth, leftTopHeight);

            bottomLeft.Location = new Point(0, leftBottomY);
            bottomLeft.Size     = new Point(columnWidth, leftBottomHeight);

            topRight.Location = new Point(rightColumnX, 0);
            topRight.Size     = new Point(rightColumnWidth, rightTopHeight);

            bottomRight.Location = new Point(rightColumnX, rightBottomY);
            bottomRight.Size     = new Point(rightColumnWidth, rightBottomHeight);

            if (_sidebarPanel != null)
            {
                _sidebarPanel.Location = new Point(sidebarX, 0);
                _sidebarPanel.Size     = new Point(sidebarWidth, height);
            }
        }

        private void BuildVaultView(Panel parent, VaultData data, string message, string metaLabel, string noObjectivesText)
        {
            var list = new FlowPanel()
            {
                Parent              = parent,
                Location            = Point.Zero,
                WidthSizingMode     = SizingMode.Fill,
                HeightSizingMode    = SizingMode.Fill,
                FlowDirection       = ControlFlowDirection.SingleTopToBottom,
                ControlPadding      = new Vector2(0, 4),
                OuterControlPadding = Vector2.Zero,
                CanScroll           = true,
                ShowBorder          = false
            };

            var children = new List<Control>();

            void Add(Control control)
            {
                control.Width = Math.Max(80, GetVaultAvailableWidth(list));
                control.RecalculateLayout();
                control.Parent = list;
                children.Add(control);
            }

            if (!string.IsNullOrWhiteSpace(message))
            {
                Add(new VaultMessageControl(message));
            }
            else if (data != null)
            {
                if (data.MetaProgressComplete > 0)
                {
                    Add(new VaultMetaControl(data, metaLabel));
                }

                var objectives = data.Objectives
                    .Select((objective, index) => (objective, index))
                    .OrderBy(t => t.objective.Claimed ? 2 : t.objective.IsComplete ? 0 : 1)
                    .ThenBy(t => t.index)
                    .Select(t => t.objective)
                    .ToList();

                if (objectives.Count == 0)
                {
                    Add(new VaultMessageControl(noObjectivesText));
                }
                else
                {
                    foreach (var objective in objectives)
                    {
                        Add(new VaultObjectiveControl(objective));
                    }
                }
            }

            void ApplyWidth(int width)
            {
                foreach (var child in children)
                {
                    if (child.Width != width)
                    {
                        child.Width = width;
                    }

                    child.RecalculateLayout();
                }
            }

            void UpdateWidths()
            {
                int availableWidth = GetVaultAvailableWidth(list);
                bool needsScroll = GetVaultTotalHeight(children) > list.Height;
                int width = Math.Max(80, availableWidth - (needsScroll ? 20 : 0));

                ApplyWidth(width);

                bool needsScrollAfter = GetVaultTotalHeight(children) > list.Height;
                if (needsScrollAfter != needsScroll)
                {
                    int correctedWidth = Math.Max(80, availableWidth - (needsScrollAfter ? 20 : 0));
                    if (correctedWidth != width)
                    {
                        ApplyWidth(correctedWidth);
                    }
                }
            }

            list.ContentResized += (sender, args) => UpdateWidths();
            UpdateWidths();
        }

        private static int GetVaultAvailableWidth(FlowPanel list)
        {
            return list.ContentRegion.Width > 0 ? list.ContentRegion.Width : list.Width;
        }

        private static int GetVaultTotalHeight(List<Control> children)
        {
            int total = 0;

            for (int i = 0; i < children.Count; i++)
            {
                if (i > 0)
                {
                    total += 4;
                }

                total += children[i].Height;
            }

            return total;
        }

        private sealed class VaultMessageControl : Control
        {
            private readonly string _text;
            private List<string> _lines = new List<string>();
            private int _laidOutWidth = -1;

            public VaultMessageControl(string text)
            {
                _text = text ?? string.Empty;
                BasicTooltipText = _text;
            }

            public override void RecalculateLayout()
            {
                if (Width <= 0 || Width == _laidOutWidth) return;
                _laidOutWidth = Width;

                var font = DailiesTheme.Font14;
                var wrapped = WrapTextForWidth(font, _text, Math.Max(0, Width - 16));
                _lines = wrapped.Split(new[] { '\n' }, StringSplitOptions.None).ToList();
                Height = 8 + Math.Max(1, _lines.Count) * (font.LineHeight + 2) + 8;
            }

            protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
            {
                var font = DailiesTheme.Font14;
                int y = 8;

                foreach (var line in _lines)
                {
                    spriteBatch.DrawStringOnCtrl(
                        this,
                        line,
                        font,
                        new Rectangle(8, y, Math.Max(0, bounds.Width - 16), font.LineHeight),
                        DailiesTheme.TextMuted,
                        false,
                        HorizontalAlignment.Left,
                        VerticalAlignment.Top);
                    y += font.LineHeight + 2;
                }
            }
        }

        private sealed class VaultMetaControl : Control
        {
            private const int Pad = 8;
            private const int HeaderHeight = 44;
            private const int BarHeight = 5;
            private const int BarTop = 30;

            private readonly VaultData _data;
            private readonly string _metaLabel;

            public VaultMetaControl(VaultData data, string metaLabel)
            {
                _data = data;
                _metaLabel = metaLabel ?? string.Empty;
                Height = HeaderHeight;

                bool complete = data.MetaProgressCurrent >= data.MetaProgressComplete;
                bool claimed = data.MetaRewardClaimed;
                BasicTooltipText = $"{_metaLabel}: {data.MetaProgressCurrent} / {data.MetaProgressComplete}"
                                 + (claimed ? "\n" + HomeTabStrings.Claimed : complete ? "\n" + HomeTabStrings.ReadyToClaim : string.Empty);
            }

            protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
            {
                bool complete = _data.MetaProgressCurrent >= _data.MetaProgressComplete;
                bool claimed = _data.MetaRewardClaimed;
                Color accent = claimed ? DailiesTheme.ClaimedGreen : complete ? DailiesTheme.ReadyGold : DailiesTheme.ProgressBlue;

                spriteBatch.FillRounded(this, bounds, DailiesTheme.CardBackground);
                if (complete && !claimed)
                {
                    spriteBatch.FillRounded(this, bounds, DailiesTheme.GoldTint);
                }

                spriteBatch.OutlineRounded(this, bounds, complete && !claimed ? DailiesTheme.Gold * 0.7f : DailiesTheme.CardBorder);
                spriteBatch.Fill(this, new Rectangle(0, 6, 3, bounds.Height - 12), accent);

                int ready = _data.Objectives.Count(o => o.IsComplete && !o.Claimed);
                string status = claimed ? HomeTabStrings.Claimed
                              : complete ? HomeTabStrings.ReadyToClaim
                              : ready > 0 ? string.Format(HomeTabStrings.ToClaimFormat, ready)
                              : HomeTabStrings.InProgress;
                Color statusColor = claimed ? DailiesTheme.TextMuted : complete ? DailiesTheme.ReadyGold : DailiesTheme.TextTip;

                int statusWidth = Math.Min(
                    Math.Max(86, (int)Math.Ceiling(DailiesTheme.Font12.MeasureString(status).Width) + 4),
                    Math.Max(0, bounds.Width - Pad * 2));
                int titleWidth = Math.Max(0, bounds.Width - Pad * 2 - statusWidth - 8);

                string title = $"{_metaLabel}   {_data.MetaProgressCurrent} / {_data.MetaProgressComplete}";
                spriteBatch.DrawStringOnCtrl(
                    this,
                    TrimTextToWidth(title, titleWidth, DailiesTheme.Font14),
                    DailiesTheme.Font14,
                    new Rectangle(Pad, 4, titleWidth, 20),
                    claimed ? DailiesTheme.TextMuted : DailiesTheme.TextPrimary,
                    false,
                    HorizontalAlignment.Left,
                    VerticalAlignment.Middle);

                spriteBatch.DrawStringOnCtrl(
                    this,
                    status,
                    DailiesTheme.Font12,
                    new Rectangle(bounds.Width - Pad - statusWidth, 4, statusWidth, 20),
                    statusColor,
                    false,
                    HorizontalAlignment.Right,
                    VerticalAlignment.Middle);

                float fraction = _data.MetaProgressComplete > 0
                    ? (float)_data.MetaProgressCurrent / _data.MetaProgressComplete
                    : 0f;
                spriteBatch.ProgressBar(
                    this,
                    new Rectangle(Pad, BarTop, Math.Max(0, bounds.Width - Pad * 2), BarHeight),
                    fraction,
                    claimed ? DailiesTheme.ClaimedGreen * 0.8f : complete ? DailiesTheme.ReadyGold : DailiesTheme.ProgressBlue);
            }
        }

        private sealed class VaultObjectiveControl : Control
        {
            private const int Pad = 8;
            private const int RowHeight = 32;
            private const int AccentWidth = 3;
            private const int BadgeHeight = 16;
            private const int AcclaimIcon = 16;

            private readonly VaultObjective _objective;
            private readonly string _title;
            private readonly string _progress;
            private readonly string _acclaim;
            private readonly string _trackLabel;
            private readonly Color _trackColor;
            private readonly Color _accent;

            public VaultObjectiveControl(VaultObjective objective)
            {
                _objective = objective;
                _title = objective.Title ?? HomeTabStrings.ObjectiveFallback;
                _progress = objective.Claimed
                    ? HomeTabStrings.Claimed
                    : $"{Math.Min(objective.ProgressCurrent, objective.ProgressComplete)}/{objective.ProgressComplete}";
                _acclaim = objective.Acclaim.ToString();
                _trackLabel = DailiesTheme.TrackLabel(objective.Track);
                _trackColor = DailiesTheme.TrackColor(objective.Track);
                _accent = objective.Claimed ? DailiesTheme.ClaimedGreen
                        : objective.IsComplete ? DailiesTheme.Gold
                        : DailiesTheme.ProgressBlue;

                Height = RowHeight;
                BasicTooltipText = $"{_title}\n{_trackLabel}  {objective.ProgressCurrent}/{objective.ProgressComplete}"
                                 + $"  •  {objective.Acclaim} {HomeTabStrings.AstralAcclaim}"
                                 + (objective.Claimed ? "\n" + HomeTabStrings.Claimed
                                    : objective.IsComplete ? "\n" + HomeTabStrings.ReadyToClaim
                                    : string.Empty);
            }

            protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
            {
                if (MouseOver)
                {
                    spriteBatch.Fill(this, bounds, new Color(255, 255, 255) * 0.06f);
                }

                spriteBatch.Fill(this, new Rectangle(0, 6, AccentWidth, bounds.Height - 12), _accent);

                int x = Pad;
                var badge = spriteBatch.Pill(
                    this,
                    x,
                    (bounds.Height - BadgeHeight) / 2,
                    BadgeHeight,
                    _trackLabel,
                    DailiesTheme.Font12,
                    _trackColor * 0.30f,
                    Color.Lerp(_trackColor, Color.White, 0.55f));
                x = badge.Right + 8;

                int right = bounds.Width - Pad;
                var acclaimRect = spriteBatch.AcclaimAmount(
                    this,
                    right,
                    (bounds.Height - AcclaimIcon) / 2,
                    AcclaimIcon,
                    _acclaim,
                    DailiesTheme.Font12,
                    _objective.Claimed ? DailiesTheme.TextMuted : DailiesTheme.TextTip,
                    alignRight: true);
                int progressRight = acclaimRect.X - 10;
                int progressWidth = (int)Math.Ceiling(DailiesTheme.Font12.MeasureString(_progress).Width);
                var progressRect = new Rectangle(progressRight - progressWidth, 0, progressWidth, bounds.Height);
                var titleRect = new Rectangle(x, 0, Math.Max(0, progressRect.X - 10 - x), bounds.Height);

                spriteBatch.DrawStringOnCtrl(
                    this,
                    _progress,
                    DailiesTheme.Font12,
                    progressRect,
                    _objective.Claimed ? DailiesTheme.TextMuted
                  : _objective.IsComplete ? DailiesTheme.ReadyGold
                  : DailiesTheme.TextTip,
                    false,
                    HorizontalAlignment.Right,
                    VerticalAlignment.Middle);

                spriteBatch.DrawStringOnCtrl(
                    this,
                    TrimTextToWidth(_title, titleRect.Width, DailiesTheme.Font14),
                    DailiesTheme.Font14,
                    titleRect,
                    _objective.Claimed ? DailiesTheme.TextMuted : DailiesTheme.TextPrimary,
                    false,
                    HorizontalAlignment.Left,
                    VerticalAlignment.Middle);
            }
        }

        private static void LayoutDailiesMessage(Panel parent, Label message, string text)
        {
            var width = GetPaddedContentWidth(parent);
            var wrapped = WrapTextForWidth(message, text, width);

            message.WrapText = false;
            if (message.Text != wrapped)
            {
                message.Text = wrapped;
            }

            if (message.Width != width)
            {
                message.Width = width;
            }

            RefreshWrappedLabel(message);
            message.Location = new Point(10, 10);
        }

        private static void RefreshWrappedLabel(Label label)
        {
            // LabelBase wraps text using the previous LabelRegion width, so a
            // second pass is needed after the width changes to reflow correctly.
            label.RecalculateLayout();
            label.RecalculateLayout();
        }

        private static int GetPaddedContentWidth(Panel parent)
        {
            var width = parent.Width;

            if (parent.Parent != null)
            {
                width = Math.Min(width, parent.Parent.Width);
            }

            return Math.Max(0, width - 20);
        }

        private static string WrapTextForWidth(Label label, string text, int maxWidth)
        {
            return WrapTextForWidth(label.Font, text, maxWidth);
        }

        private static string WrapTextForWidth(BitmapFont font, string text, int maxWidth)
        {
            if (string.IsNullOrWhiteSpace(text) || maxWidth <= 0) return text;

            var result = new StringBuilder();

            foreach (var paragraph in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                var line = new StringBuilder();

                foreach (var word in paragraph.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var candidate = line.Length == 0 ? word : line + " " + word;

                    if (font.MeasureString(candidate).Width <= maxWidth)
                    {
                        if (line.Length > 0)
                        {
                            line.Append(' ');
                        }

                        line.Append(word);
                        continue;
                    }

                    if (line.Length > 0)
                    {
                        result.Append(line).Append('\n');
                        line.Clear();
                    }

                    var remaining = word;
                    while (remaining.Length > 1 && font.MeasureString(remaining).Width > maxWidth)
                    {
                        var length = remaining.Length - 1;
                        while (length > 1 && font.MeasureString(remaining.Substring(0, length)).Width > maxWidth)
                        {
                            length--;
                        }

                        result.Append(remaining.Substring(0, length)).Append('\n');
                        remaining = remaining.Substring(length);
                    }

                    line.Append(remaining);
                }

                result.Append(line).Append('\n');
            }

            return result.ToString().TrimEnd('\n');
        }

        private static void BuildFeaturedNews(Panel parent, RssItem item, string emptyMessage = null, int descriptionLineLimit = 0)
        {
            emptyMessage = emptyMessage ?? HomeTabStrings.NoNewsAvailable;

            var scrollPanel = new Panel()
            {
                Parent           = parent,
                Location         = Point.Zero,
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            // Panel.CanScroll must be set after the panel has its size/parent set.
            scrollPanel.CanScroll = true;

            var labels = new List<KeyValuePair<Label, string>>();
            var lineLimits = new Dictionary<Label, int>();

            if (item == null)
            {
                var noNews = new Label()
                {
                    Parent         = scrollPanel,
                    Text           = emptyMessage,
                    Font           = Content.DefaultFont14,
                    TextColor      = Color.White,
                    WrapText       = true,
                    AutoSizeWidth  = false,
                    AutoSizeHeight = true
                };

                labels.Add(new KeyValuePair<Label, string>(noNews, emptyMessage));
            }
            else
            {
                var title = new Label()
                {
                    Parent         = scrollPanel,
                    Text           = item.Title,
                    Font           = Content.GetFont(ContentService.FontFace.Menomonia, ContentService.FontSize.Size24, ContentService.FontStyle.Regular),
                    TextColor      = Color.White,
                    WrapText       = true,
                    AutoSizeWidth  = false,
                    AutoSizeHeight = true
                };

                if (!string.IsNullOrWhiteSpace(item.Link))
                {
                    title.BasicTooltipText = $"{item.Title}\n\n{HomeTabStrings.OpenInBrowser}";
                    title.Click += (sender, args) => OpenLink(item.Link);
                }

                labels.Add(new KeyValuePair<Label, string>(title, item.Title));

                var meta = string.Join("  •  ", new[] { item.Published, item.Author }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
                if (!string.IsNullOrWhiteSpace(meta))
                {
                    var metaLabel = new Label()
                    {
                        Parent         = scrollPanel,
                        Text           = meta,
                        Font           = Content.DefaultFont14,
                        TextColor      = Color.LightGray,
                        WrapText       = true,
                        AutoSizeWidth  = false,
                        AutoSizeHeight = true
                    };

                    labels.Add(new KeyValuePair<Label, string>(metaLabel, meta));
                    lineLimits[metaLabel] = 1;
                }

                if (!string.IsNullOrWhiteSpace(item.Description))
                {
                    var description = new Label()
                    {
                        Parent         = scrollPanel,
                        Text           = item.Description,
                        Font           = Content.DefaultFont16,
                        TextColor      = Color.White,
                        WrapText       = true,
                        AutoSizeWidth  = false,
                        AutoSizeHeight = true
                    };

                    labels.Add(new KeyValuePair<Label, string>(description, item.Description));

                    if (descriptionLineLimit > 0)
                    {
                        lineLimits[description] = descriptionLineLimit;
                    }
                }

                if (!string.IsNullOrWhiteSpace(item.Link))
                {
                    var link = new Label()
                    {
                        Parent           = scrollPanel,
                        Text             = HomeTabStrings.OpenInBrowser,
                        Font             = Content.DefaultFont12,
                        TextColor        = Color.LightGray,
                        WrapText         = true,
                        AutoSizeWidth    = false,
                        AutoSizeHeight   = true,
                        BasicTooltipText = item.Link
                    };

                    link.Click += (sender, args) => OpenLink(item.Link);
                    labels.Add(new KeyValuePair<Label, string>(link, HomeTabStrings.OpenInBrowser));
                }
            }

            scrollPanel.Resized += (sender, args) => LayoutFeaturedNews(parent, labels, lineLimits);
            parent.Resized += (sender, args) => LayoutFeaturedNews(parent, labels, lineLimits);
            scrollPanel.ContentResized += (sender, args) => LayoutFeaturedNews(parent, labels, lineLimits);
            LayoutFeaturedNews(parent, labels, lineLimits);
        }

        private static void LayoutFeaturedNews(Panel parent, IList<KeyValuePair<Label, string>> labels, IDictionary<Label, int> lineLimits = null)
        {
            var width = GetPaddedContentWidth(parent);
            var y = 10;

            foreach (var entry in labels)
            {
                var label = entry.Key;
                var wrapped = WrapTextForWidth(label, entry.Value, width);

                if (lineLimits != null
                 && lineLimits.TryGetValue(label, out var maxLines)
                 && maxLines > 0)
                {
                    wrapped = CropToLines(wrapped, maxLines, width, label.Font);
                }

                label.WrapText = false;
                if (label.Text != wrapped)
                {
                    label.Text = wrapped;
                }

                if (label.Width != width)
                {
                    label.Width = width;
                }

                RefreshWrappedLabel(label);
                label.Location = new Point(10, y);
                y += label.Height + 6;
            }
        }

        private static string CropToLines(string text, int maxLines, int maxWidth, BitmapFont font)
        {
            if (string.IsNullOrEmpty(text) || maxLines <= 0) return text;

            var lines = text.Split('\n');
            if (lines.Length <= maxLines) return text;

            var keptLines = lines.Take(maxLines).ToArray();
            keptLines[maxLines - 1] = CropLineWithEllipsis(keptLines[maxLines - 1], maxWidth, font);

            return string.Join("\n", keptLines);
        }

        private static string CropLineWithEllipsis(string text, int maxWidth, BitmapFont font)
        {
            const string ellipsis = "...";

            if (string.IsNullOrEmpty(text)) return ellipsis;
            if (font.MeasureString(text + ellipsis).Width <= maxWidth) return text + ellipsis;

            return TrimTextToWidth(text, maxWidth, font);
        }

        private static string TrimTextToWidth(string text, int maxWidth, BitmapFont font)
        {
            const string ellipsis = "...";

            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return text ?? string.Empty;

            text = text.Replace("\r", " ").Replace('\n', ' ');

            if (font.MeasureString(text).Width <= maxWidth) return text;

            var ellipsisWidth = font.MeasureString(ellipsis).Width;
            var availableWidth = maxWidth - ellipsisWidth;

            if (availableWidth <= 0) return ellipsis;

            var low = 0;
            var high = text.Length;

            while (low < high)
            {
                var middle = (low + high + 1) / 2;

                if (font.MeasureString(text.Substring(0, middle)).Width <= availableWidth)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return text.Substring(0, low).TrimEnd() + ellipsis;
        }

        private static void BuildFeedMenu(Panel parent, IEnumerable<RssItem> items, int skip = 0)
        {
            var scrollPanel = new Panel()
            {
                Parent           = parent,
                Location         = Point.Zero,
                WidthSizingMode  = SizingMode.Fill,
                HeightSizingMode = SizingMode.Fill
            };

            var rows = new List<FeedItemRow>();
            var feedItems = items
                .OrderByDescending(entry => entry.PublishedAt)
                .Skip(skip)
                .ToList();
            bool layingOut = false;

            void LayoutRows()
            {
                if (layingOut) return;
                layingOut = true;

                try
                {
                    int desiredRows = FeedItemHeight > 0
                        ? Math.Max(0, scrollPanel.Height / FeedItemHeight)
                        : 0;
                    desiredRows = Math.Min(desiredRows, feedItems.Count);

                    while (rows.Count > desiredRows)
                    {
                        int lastIndex = rows.Count - 1;
                        var last = rows[lastIndex];
                        rows.RemoveAt(lastIndex);
                        last.Parent = null;
                        last.Dispose();
                    }

                    while (rows.Count < desiredRows)
                    {
                        int index = rows.Count;
                        rows.Add(new FeedItemRow(feedItems[index], index % 2 == 0) { Parent = scrollPanel });
                    }

                    int width = Math.Max(0, scrollPanel.Width);
                    int y = 0;

                    foreach (var row in rows)
                    {
                        row.Width = width;
                        row.Location = new Point(0, y);
                        row.RecalculateLayout();
                        y += row.Height;
                    }
                }
                finally
                {
                    layingOut = false;
                }
            }

            scrollPanel.Resized += (sender, args) => LayoutRows();
            parent.Resized += (sender, args) => LayoutRows();
            scrollPanel.ContentResized += (sender, args) => LayoutRows();
            LayoutRows();
        }

        private sealed class FeedItemRow : Control
        {
            private readonly RssItem _item;
            private readonly bool _tinted;
            private readonly string _dayText;
            private readonly string _monthText;
            private int _laidOutWidth = -1;
            private int _dateWidth;
            private List<string> _titleLines = new List<string>();

            public FeedItemRow(RssItem item, bool tinted)
            {
                _item = item;
                _tinted = tinted;

                if (item.PublishedAt != default(DateTimeOffset))
                {
                    var localDate = item.PublishedAt.ToLocalTime();
                    _dayText = localDate.Day.ToString(CultureInfo.CurrentUICulture);
                    _monthText = localDate.ToString("MMM", CultureInfo.CurrentUICulture);
                }
                else
                {
                    _dayText = string.Empty;
                    _monthText = string.Empty;
                }

                Height = FeedItemHeight;
                BasicTooltipText = BuildTooltip(item);
            }

            public override void RecalculateLayout()
            {
                if (Width <= 0 || Width == _laidOutWidth) return;
                _laidOutWidth = Width;

                var titleFont = Content.DefaultFont16;
                int dateWidth = string.IsNullOrWhiteSpace(_dayText) && string.IsNullOrWhiteSpace(_monthText)
                    ? 0
                    : FeedDateWidth;
                int gap = dateWidth > 0 ? 10 : 0;
                int titleWidth = Math.Max(0, Width - 20 - dateWidth - gap);

                _dateWidth = dateWidth;

                var wrapped = WrapTextForWidth(titleFont, _item.Title, titleWidth);
                wrapped = CropToLines(wrapped, 2, titleWidth, titleFont);
                _titleLines = wrapped.Split(new[] { '\n' }, StringSplitOptions.None).ToList();
            }

            protected override void OnClick(MouseEventArgs e)
            {
                base.OnClick(e);

                if (!string.IsNullOrWhiteSpace(_item.Link))
                {
                    OpenLink(_item.Link);
                }
            }

            protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
            {
                if (_tinted)
                {
                    spriteBatch.DrawOnCtrl(this, FeedItemFadeTexture.Texture, bounds, Color.Black * 0.7f);
                }

                if (MouseOver)
                {
                    spriteBatch.DrawOnCtrl(this, ContentService.Textures.Pixel, bounds, new Color(255, 255, 255) * 0.06f);
                }

                var titleFont = Content.DefaultFont16;
                var dayFont = Content.DefaultFont32;
                var monthFont = Content.DefaultFont12;
                int titleWidth = Math.Max(0, bounds.Width - 20 - _dateWidth - (_dateWidth > 0 ? 10 : 0));
                int totalTitleHeight = _titleLines.Count * titleFont.LineHeight;
                int titleY = Math.Max(0, (bounds.Height - totalTitleHeight) / 2);

                for (int i = 0; i < _titleLines.Count; i++)
                {
                    spriteBatch.DrawStringOnCtrl(
                        this,
                        _titleLines[i],
                        titleFont,
                        new Rectangle(10, titleY + i * titleFont.LineHeight, titleWidth, titleFont.LineHeight),
                        Color.White,
                        false,
                        HorizontalAlignment.Left,
                        VerticalAlignment.Top);
                }

                if (_dateWidth > 0)
                {
                    int dayHeight = dayFont.LineHeight;
                    int monthHeight = monthFont.LineHeight;
                    int dateX = bounds.Width - 10 - _dateWidth;
                    int dateY = Math.Max(0, (bounds.Height - dayHeight - monthHeight) / 2);

                    spriteBatch.DrawStringOnCtrl(
                        this,
                        _dayText,
                        dayFont,
                        new Rectangle(dateX, dateY, _dateWidth, dayHeight),
                        Color.White,
                        false,
                        HorizontalAlignment.Center,
                        VerticalAlignment.Top);

                    spriteBatch.DrawStringOnCtrl(
                        this,
                        _monthText,
                        monthFont,
                        new Rectangle(dateX, dateY + dayHeight, _dateWidth, monthHeight),
                        Color.LightGray,
                        false,
                        HorizontalAlignment.Center,
                        VerticalAlignment.Top);
                }

                spriteBatch.DrawOnCtrl(
                    this,
                    ContentService.Textures.Pixel,
                    new Rectangle(0, bounds.Height - 1, bounds.Width, 1),
                    new Color(255, 255, 255) * 0.08f);
            }
        }

        private static void ApplyMenuTextTrimming(Menu menu, IList<KeyValuePair<MenuItem, string>> items)
        {
            var width = Math.Max(0, menu.Width - 12);

            foreach (var entry in items)
            {
                var trimmed = TrimTextToWidth(entry.Value, width, Content.DefaultFont16);

                if (entry.Key.Text != trimmed)
                {
                    entry.Key.Text = trimmed;
                }
            }
        }

        private static void OpenLink(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Failed to open link {url}.", url);
            }
        }

        private static string BuildTooltip(RssItem item)
        {
            var lines = new List<string>();

            if (!string.IsNullOrWhiteSpace(item.Title)) lines.Add(item.Title);

            var meta = string.Join("  •  ", new[] { item.Published, item.Author }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
            if (!string.IsNullOrWhiteSpace(meta)) lines.Add(meta);

            if (!string.IsNullOrWhiteSpace(item.Description)) lines.Add(item.Description);
            if (!string.IsNullOrWhiteSpace(item.Link)) lines.Add(item.Link);

            return string.Join("\n", lines);
        }

        protected override void Update(GameTime gameTime)
        {
            if (_feedsDirty && _homeTabPanel != null)
            {
                _feedsDirty = false;
                RebuildHomeTab();
            }

            if (DateTime.Now >= _nextHourlyFeedRefresh)
            {
                _nextHourlyFeedRefresh = GetNextHourlyFeedRefreshTime(DateTime.Now);
                _ = RefreshFeedsHourlyAsync();
            }

            if (_dailiesNeedsRetry
             && IsBlockAssigned(DailiesBlockId)
             && !_dailiesLoading
             && DateTime.UtcNow >= _nextDailiesAttempt)
            {
                _nextDailiesAttempt = DateTime.UtcNow.AddSeconds(5);
                _ = LoadDailies();
            }

            if (_dailiesDirty && _dailiesPanel != null)
            {
                _dailiesPanel.ClearChildren();
                BuildVaultView(_dailiesPanel, _dailiesData, _dailiesMessage, HomeTabStrings.DailyMeta, HomeTabStrings.DailiesNoObjectives);
                _dailiesDirty = false;
            }

            if (_weekliesNeedsRetry
             && IsBlockAssigned(WeekliesBlockId)
             && !_weekliesLoading
             && DateTime.UtcNow >= _nextWeekliesAttempt)
            {
                _nextWeekliesAttempt = DateTime.UtcNow.AddSeconds(5);
                _ = LoadWeeklies();
            }

            if (_weekliesDirty && _weekliesPanel != null)
            {
                _weekliesPanel.ClearChildren();
                BuildVaultView(_weekliesPanel, _weekliesData, _weekliesMessage, HomeTabStrings.WeeklyMeta, HomeTabStrings.WeekliesNoObjectives);
                _weekliesDirty = false;
            }
        }

        /// <inheritdoc />
        protected override void Unload()
        {
            Gw2ApiManager.SubtokenUpdated -= OnSubtokenUpdated;
            HomeTabBlockRegistry.BlocksChanged -= OnRegistryBlocksChanged;
            Overlay.UserLocaleChanged -= OnUserLocaleChanged;

            _topLeftBlock.SettingChanged -= OnAssignmentChanged;
            _topRightBlock.SettingChanged -= OnAssignmentChanged;
            _bottomLeftBlock.SettingChanged -= OnAssignmentChanged;
            _bottomRightBlock.SettingChanged -= OnAssignmentChanged;
            _leftColumnSplit.SettingChanged -= OnColumnSplitChanged;
            _rightColumnSplit.SettingChanged -= OnColumnSplitChanged;

            RemoveModuleTab();

            if (_homeTabPanel != null)
            {
                _homeTabPanel.Resized -= HomeTabOnResized;
                _homeTabPanel.Dispose();
                _homeTabPanel = null;
            }

            _topLeftPanel = null;
            _topRightPanel = null;
            _bottomLeftPanel = null;
            _bottomRightPanel = null;
            _dailiesPanel = null;
            _weekliesPanel = null;

            _homeIcon?.Dispose();
            _homeIcon = null;

            _rawApiClient?.Dispose();
            _rawApiClient = null;
        }

        private void RemoveModuleTab()
        {
            if (_moduleTab == null) return;

            var window = Overlay?.BlishHudWindow;

            if (window != null)
            {
                // Blish HUD's RemoveTab does not navigate away when the selected tab is removed.
                // Select another tab first so the Home Tab view is unloaded cleanly.
                if (GetNonPublicMemberValue(window, "_tabs") is IList tabs)
                {
                    var index = tabs.IndexOf(_moduleTab);

                    if (index >= 0 && window.SelectedTabIndex == index && tabs.Count > 1)
                    {
                        window.SelectedTabIndex = index == 0 ? 1 : 0;
                    }
                }

                window.RemoveTab(_moduleTab);
            }

            _moduleTab = null;
        }

        private sealed class VaultObjective
        {
            public int Id { get; set; }
            public string Title { get; set; }
            public string Track { get; set; }
            public int Acclaim { get; set; }
            public int ProgressCurrent { get; set; }
            public int ProgressComplete { get; set; }
            public bool Claimed { get; set; }
            public bool IsComplete => ProgressComplete > 0 && ProgressCurrent >= ProgressComplete;
        }

        private sealed class VaultData
        {
            public int MetaProgressCurrent { get; set; }
            public int MetaProgressComplete { get; set; }
            public int MetaRewardAstral { get; set; }
            public bool MetaRewardClaimed { get; set; }
            public List<VaultObjective> Objectives { get; set; } = new List<VaultObjective>();
        }

        private sealed class RssItem
        {
            public string Title { get; set; }
            public string Link { get; set; }
            public string Published { get; set; }
            public DateTimeOffset PublishedAt { get; set; }
            public string Author { get; set; }
            public string Description { get; set; }
        }

    }

    internal static class DailiesTheme
    {
        public static readonly Color CardBackground = Color.Black * 0.45f;
        public static readonly Color CardBorder     = new Color(255, 255, 255) * 0.10f;
        public static readonly Color TrackBack      = new Color(255, 255, 255) * 0.12f;

        public static readonly Color TextPrimary = Color.White;
        public static readonly Color TextTip     = new Color(0xDC, 0xDC, 0xDC);
        public static readonly Color TextMuted   = new Color(150, 150, 155);

        public static readonly Color Gold         = new Color(0xE6, 0xB8, 0x4C);
        public static readonly Color ReadyGold    = new Color(0xF5, 0xC5, 0x42);
        public static readonly Color GoldTint     = new Color(0xE6, 0xB8, 0x4C) * 0.07f;
        public static readonly Color ClaimedGreen = new Color(118, 158, 120);
        public static readonly Color ProgressBlue = new Color(84, 160, 226);

        public static readonly Color TrackPve = new Color(32, 160, 150);
        public static readonly Color TrackPvp = new Color(196, 48, 68);
        public static readonly Color TrackWvw = new Color(226, 140, 30);

        private static readonly AsyncTexture2D AcclaimTexture = AsyncTexture2D.FromAssetId(3124964);

        public static BitmapFont Font12 => Content.DefaultFont12;
        public static BitmapFont Font14 => Content.DefaultFont14;

        public static Color TrackColor(string track)
        {
            switch ((track ?? string.Empty).ToLowerInvariant())
            {
                case "pvp": return TrackPvp;
                case "wvw": return TrackWvw;
                default:    return TrackPve;
            }
        }

        public static string TrackLabel(string track)
        {
            switch ((track ?? string.Empty).ToLowerInvariant())
            {
                case "pvp": return "PvP";
                case "wvw": return "WvW";
                default:    return "PvE";
            }
        }

        public static void Fill(this SpriteBatch sb, Control ctrl, Rectangle r, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            sb.DrawOnCtrl(ctrl, ContentService.Textures.Pixel, r, color);
        }

        public static void Outline(this SpriteBatch sb, Control ctrl, Rectangle r, Color color, int t = 1)
        {
            sb.Fill(ctrl, new Rectangle(r.Left, r.Top, r.Width, t), color);
            sb.Fill(ctrl, new Rectangle(r.Left, r.Bottom - t, r.Width, t), color);
            sb.Fill(ctrl, new Rectangle(r.Left, r.Top + t, t, r.Height - 2 * t), color);
            sb.Fill(ctrl, new Rectangle(r.Right - t, r.Top + t, t, r.Height - 2 * t), color);
        }

        public static void FillRounded(this SpriteBatch sb, Control ctrl, Rectangle r, Color color)
        {
            if (r.Width < 6 || r.Height < 6)
            {
                sb.Fill(ctrl, r, color);
                return;
            }

            sb.Fill(ctrl, new Rectangle(r.X + 2, r.Y, r.Width - 4, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X, r.Y + 2, r.Width, r.Height - 4), color);
            sb.Fill(ctrl, new Rectangle(r.X + 1, r.Bottom - 2, r.Width - 2, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X + 2, r.Bottom - 1, r.Width - 4, 1), color);
        }

        public static void OutlineRounded(this SpriteBatch sb, Control ctrl, Rectangle r, Color color)
        {
            if (r.Width < 6 || r.Height < 6)
            {
                sb.Outline(ctrl, r, color);
                return;
            }

            sb.Fill(ctrl, new Rectangle(r.X + 2, r.Y, r.Width - 4, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X + 2, r.Bottom - 1, r.Width - 4, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X, r.Y + 2, 1, r.Height - 4), color);
            sb.Fill(ctrl, new Rectangle(r.Right - 1, r.Y + 2, 1, r.Height - 4), color);
            sb.Fill(ctrl, new Rectangle(r.X + 1, r.Y + 1, 1, 1), color);
            sb.Fill(ctrl, new Rectangle(r.Right - 2, r.Y + 1, 1, 1), color);
            sb.Fill(ctrl, new Rectangle(r.X + 1, r.Bottom - 2, 1, 1), color);
            sb.Fill(ctrl, new Rectangle(r.Right - 2, r.Bottom - 2, 1, 1), color);
        }

        public static void ProgressBar(this SpriteBatch sb, Control ctrl, Rectangle r, float fraction, Color fill)
        {
            sb.Fill(ctrl, r, TrackBack);
            int w = (int)Math.Round(r.Width * MathHelper.Clamp(fraction, 0f, 1f));
            sb.Fill(ctrl, new Rectangle(r.X, r.Y, w, r.Height), fill);
        }

        public static int AmountWidth(BitmapFont font, string amount, int iconSize)
        {
            return (int)Math.Ceiling(font.MeasureString(amount).Width) + 2 + iconSize;
        }

        public static Rectangle AcclaimAmount(this SpriteBatch sb, Control ctrl, int x, int y, int height, string amount,
                                              BitmapFont font, Color color, bool alignRight = false)
        {
            int iconSize = height;
            int w = AmountWidth(font, amount, iconSize);
            var r = new Rectangle(alignRight ? x - w : x, y, w, height);
            sb.DrawStringOnCtrl(ctrl, amount, font, new Rectangle(r.X, r.Y, w - iconSize - 2, height), color, false,
                                HorizontalAlignment.Left, VerticalAlignment.Middle);
            sb.DrawOnCtrl(ctrl, AcclaimTexture, new Rectangle(r.Right - iconSize, r.Y, iconSize, iconSize));
            return r;
        }

        public static int PillWidth(BitmapFont font, string text, int padding = 8)
        {
            return (int)Math.Ceiling(font.MeasureString(text).Width) + padding * 2;
        }

        public static Rectangle Pill(this SpriteBatch sb, Control ctrl, int x, int y, int height, string text,
                                     BitmapFont font, Color background, Color foreground, bool alignRight = false)
        {
            int w = PillWidth(font, text);
            var r = new Rectangle(alignRight ? x - w : x, y, w, height);
            sb.FillRounded(ctrl, r, background);
            sb.DrawStringOnCtrl(ctrl, text, font, r, foreground, false, HorizontalAlignment.Center, VerticalAlignment.Middle);
            return r;
        }
    }

}
