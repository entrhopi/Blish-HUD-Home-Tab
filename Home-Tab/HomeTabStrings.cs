using Blish_HUD;
using Gw2Sharp.WebApi;
using System.Globalization;
using System.Resources;

namespace entrhopi.HomeTab
{
    internal static class HomeTabStrings
    {
        private static readonly ResourceManager Resources =
            new ResourceManager("entrhopi.HomeTab.Strings.Common", typeof(HomeTabStrings).Assembly);

        private static CultureInfo ResourceCulture
        {
            get
            {
                switch (GameService.Overlay.UserLocale.Value)
                {
                    case Locale.German: return CultureInfo.GetCultureInfo("de");
                    case Locale.French: return CultureInfo.GetCultureInfo("fr");
                    case Locale.Spanish: return CultureInfo.GetCultureInfo("es");
                    default: return CultureInfo.InvariantCulture;
                }
            }
        }

        private static string Get(string name)
        {
            return Resources.GetString(name, ResourceCulture) ?? name;
        }

        public static string TabName => Get(nameof(TabName));

        public static string LatestNews => Get(nameof(LatestNews));
        public static string LatestGameUpdate => Get(nameof(LatestGameUpdate));
        public static string Gw2News => Get(nameof(Gw2News));
        public static string Dailies => Get(nameof(Dailies));
        public static string Weeklies => Get(nameof(Weeklies));
        public static string ModuleUpdates => Get(nameof(ModuleUpdates));
        public static string NewModules => Get(nameof(NewModules));
        public static string BlishModules => Get(nameof(BlishModules));
        public static string UpcomingEvents => Get(nameof(UpcomingEvents));

        public static string TopLeft => Get(nameof(TopLeft));
        public static string TopRight => Get(nameof(TopRight));
        public static string BottomLeft => Get(nameof(BottomLeft));
        public static string BottomRight => Get(nameof(BottomRight));

        public static string TopLeftDescription => Get(nameof(TopLeftDescription));
        public static string TopRightDescription => Get(nameof(TopRightDescription));
        public static string BottomLeftDescription => Get(nameof(BottomLeftDescription));
        public static string BottomRightDescription => Get(nameof(BottomRightDescription));

        public static string LayoutTitle => Get(nameof(LayoutTitle));
        public static string LayoutDescription => Get(nameof(LayoutDescription));
        public static string ResetConfig => Get(nameof(ResetConfig));
        public static string Refresh => Get(nameof(Refresh));
        public static string ModuleSettings => Get(nameof(ModuleSettings));
        public static string LeftColumnSplit => Get(nameof(LeftColumnSplit));
        public static string LeftColumnSplitDescription => Get(nameof(LeftColumnSplitDescription));
        public static string RightColumnSplit => Get(nameof(RightColumnSplit));
        public static string RightColumnSplitDescription => Get(nameof(RightColumnSplitDescription));

        public static string None => Get(nameof(None));
        public static string UnavailableSuffix => Get(nameof(UnavailableSuffix));

        public static string NoNewsAvailable => Get(nameof(NoNewsAvailable));
        public static string NoGameUpdatesAvailable => Get(nameof(NoGameUpdatesAvailable));

        public static string OpenInBrowser => Get(nameof(OpenInBrowser));

        public static string UnavailableBlock => Get(nameof(UnavailableBlock));
        public static string UnavailableBlockMessage => Get(nameof(UnavailableBlockMessage));
        public static string BlockFailedMessage => Get(nameof(BlockFailedMessage));
        public static string BlockNoContentMessage => Get(nameof(BlockNoContentMessage));
        public static string FeedBotCheck => Get(nameof(FeedBotCheck));

        public static string DailiesNoTokenNoCharacter => Get(nameof(DailiesNoTokenNoCharacter));
        public static string DailiesNoToken => Get(nameof(DailiesNoToken));
        public static string DailiesPermissionsMissing => Get(nameof(DailiesPermissionsMissing));
        public static string DailiesLoadFailed => Get(nameof(DailiesLoadFailed));
        public static string DailiesInvalidToken => Get(nameof(DailiesInvalidToken));
        public static string WeekliesNoTokenNoCharacter => Get(nameof(WeekliesNoTokenNoCharacter));
        public static string WeekliesNoToken => Get(nameof(WeekliesNoToken));
        public static string WeekliesPermissionsMissing => Get(nameof(WeekliesPermissionsMissing));
        public static string WeekliesLoadFailed => Get(nameof(WeekliesLoadFailed));
        public static string WeekliesInvalidToken => Get(nameof(WeekliesInvalidToken));

        public static string DailyMeta => Get(nameof(DailyMeta));
        public static string WeeklyMeta => Get(nameof(WeeklyMeta));
        public static string WeekliesNoObjectives => Get(nameof(WeekliesNoObjectives));
        public static string ClaimedSuffix => Get(nameof(ClaimedSuffix));
        public static string ObjectiveFallback => Get(nameof(ObjectiveFallback));
        public static string DailiesNoObjectives => Get(nameof(DailiesNoObjectives));
        public static string Claimed => Get(nameof(Claimed));
        public static string ReadyToClaim => Get(nameof(ReadyToClaim));
        public static string ToClaimFormat => Get(nameof(ToClaimFormat));
        public static string InProgress => Get(nameof(InProgress));
        public static string AstralAcclaim => Get(nameof(AstralAcclaim));
    }
}
