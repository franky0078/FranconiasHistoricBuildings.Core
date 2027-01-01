using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Localization;
using Game.Modding;
using Game.SceneFlow;
using Game.Settings;

namespace FranconiasHistoricBuildings
{
    internal enum AssetStatus
    {
        Waiting, Missing, Unavailable, Duplicate, WrongModel, Legacy, Loaded, Off, Active,
        Partial, Editor, NoEditor, Error
    }

    [FileLocation("ModsSettings/" + Id + "/" + Id)]
    [SettingsUITabOrder(Tab, VisitorsTab)]
    [SettingsUIGroupOrder(Control, Assets, About, CastleGroup, FortressGroup, PalaceGroup, ImperialGroup)]
    [SettingsUIShowGroupName(Assets, About, CastleGroup, FortressGroup, PalaceGroup, ImperialGroup)]
    public sealed partial class CoreSettings : ModSetting
    {
        internal const string Id = "FranconiasHistoricBuildings.Core";
        private const string Tab = "General", Control = "Control", Assets = "Assets", About = "About";
        private readonly Dictionary<string, MemorySource> sources = new();
        private AssetStatus veste, callenberg, ehrenburg, kaiserburg;
        private int revision;
        private static bool German => GameManager.instance?.localizationManager?.activeLocaleId == "de-DE";

        public CoreSettings(IMod mod) : base(mod) => SetDefaults();

        [SettingsUISection(Tab, Control)]
        public bool CoreEnabled { get; set; }

        public override void SetDefaults()
        {
            CoreEnabled = true;
            SetVisitorDefaults();
        }

        [SettingsUISection(Tab, Assets)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public string Veste => Text(veste, German);

        [SettingsUISection(Tab, Assets)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public string Callenberg => Text(callenberg, German);

        [SettingsUISection(Tab, Assets)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public string Ehrenburg => Text(ehrenburg, German);

        [SettingsUISection(Tab, Assets)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public string Kaiserburg => Text(kaiserburg, German);

        [SettingsUISection(Tab, About)]
        public string ModVersion => Mod.Version;

        public int StatusVersion() => unchecked(revision * 2 + (German ? 1 : 0));

        internal void Report(Profile profile, AssetStatus status)
        {
            ref var current = ref (profile is Veste.Fortress ? ref veste :
                ref (profile is FranconiasHistoricBuildings.Ehrenburg.Palace ? ref ehrenburg :
                ref (profile is FranconiasHistoricBuildings.Kaiserburg.ImperialCastle ? ref kaiserburg : ref callenberg)));
            if (current == status) return;
            current = status;
            ++revision;
        }

        internal static string Text(AssetStatus status, bool de) => status switch
        {
            AssetStatus.Missing => de ? "Nicht geladen" : "Not loaded",
            AssetStatus.Unavailable => de ? "Geladen · nicht verfügbar" : "Loaded · unavailable",
            AssetStatus.Duplicate => de ? "Mehrfach geladen" : "Duplicate assets",
            AssetStatus.WrongModel => de ? "Geladen · anderes Modell" : "Loaded · model mismatch",
            AssetStatus.Legacy => de ? "Geladen · Einzelmod aktiv" : "Loaded · standalone mod active",
            AssetStatus.Loaded => de ? "Geladen" : "Loaded",
            AssetStatus.Off => de ? "Geladen · Core aus" : "Loaded · Core off",
            AssetStatus.Active => de ? "Geladen · Core aktiv" : "Loaded · Core active",
            AssetStatus.Partial => de ? "Geladen · Core eingeschränkt" : "Loaded · partial support",
            AssetStatus.Editor => de ? "Geladen · Hofeditor aktiv" : "Loaded · courtyard editor active",
            AssetStatus.NoEditor => de ? "Geladen · Hofeditor inaktiv" : "Loaded · courtyard editor inactive",
            AssetStatus.Error => de ? "Fehler · siehe Core-Log" : "Error · see Core log",
            _ => de ? "Prüfung ausstehend" : "Awaiting detection"
        };

        private static (string Group, string Label, string Description) VersionLabels(string locale) => locale switch
        {
            "de-DE" => ("Über die Mod", "Version", "Aktuell geladene Version des Core."),
            "es-ES" => ("Acerca del mod", "Versión", "Versión del Core cargada actualmente."),
            "fr-FR" => ("À propos du mod", "Version", "Version du Core actuellement chargée."),
            "it-IT" => ("Informazioni sulla mod", "Versione", "Versione del Core attualmente caricata."),
            "pt-BR" => ("Sobre o mod", "Versão", "Versão do Core carregada no momento."),
            "pl-PL" => ("O modyfikacji", "Wersja", "Aktualnie wczytana wersja modułu Core."),
            "ru-RU" => ("О моде", "Версия", "Текущая загруженная версия Core."),
            "ja-JP" => ("このMODについて", "バージョン", "現在読み込まれているCoreのバージョンです。"),
            "ko-KR" => ("모드 정보", "버전", "현재 불러온 Core 버전입니다."),
            "zh-HANS" => ("关于模组", "版本", "当前加载的 Core 版本。"),
            "zh-HANT" => ("關於模組", "版本", "目前載入的 Core 版本。"),
            _ => ("About the mod", "Version", "Currently loaded version of the Core mod.")
        };

        internal void Register()
        {
            var manager = GameManager.instance.localizationManager;
            foreach (string locale in manager.GetSupportedLocales())
            {
                bool de = locale == "de-DE";
                var version = VersionLabels(locale);
                string details = de
                    ? "Zeigt die geladene Gebäudevorlage, unabhängig davon, ob das Gebäude in der Stadt steht."
                    : "Shows whether the building asset is loaded, even if it has not been placed in the city.";
                var entries = new Dictionary<string, string>
                {
                    [GetSettingsLocaleID()] = "Franconias Historic Buildings – Core",
                    [GetOptionTabLocaleID(Tab)] = de ? "Allgemein" : "General",
                    [GetOptionGroupLocaleID(Control)] = "Core",
                    [GetOptionGroupLocaleID(Assets)] = de ? "Gebäudevorlagen" : "Building assets",
                    [GetOptionGroupLocaleID(About)] = version.Group,
                    [GetOptionLabelLocaleID(nameof(ModVersion))] = version.Label,
                    [GetOptionDescLocaleID(nameof(ModVersion))] = version.Description,
                    [GetOptionLabelLocaleID(nameof(CoreEnabled))] = de ? "Core aktivieren" : "Enable Core",
                    [GetOptionDescLocaleID(nameof(CoreEnabled))] = de
                        ? "Schaltet alle Core-Funktionen ohne Neustart um. Ausgeschaltet gelten die ursprüngliche Besucherkapazität und Attraktivität. Vor dem Ausschalten Änderungen im Hofeditor speichern."
                        : "Toggle all Core features without restarting. Switching off restores the original visitor capacity and attractiveness. Save courtyard edits before switching off.",
                    [GetOptionLabelLocaleID(nameof(Veste))] = AssetTexts.Name(locale, FranconiasHistoricBuildings.Veste.SitePlan.Title),
                    [GetOptionLabelLocaleID(nameof(Callenberg))] = AssetTexts.Name(locale, FranconiasHistoricBuildings.Callenberg.SitePlan.Title),
                    [GetOptionDescLocaleID(nameof(Veste))] = details,
                    [GetOptionDescLocaleID(nameof(Ehrenburg))] = details,
                    [GetOptionLabelLocaleID(nameof(Ehrenburg))] = AssetTexts.Name(locale, FranconiasHistoricBuildings.Ehrenburg.SitePlan.Title),
                    [GetOptionDescLocaleID(nameof(Kaiserburg))] = details,
                    [GetOptionLabelLocaleID(nameof(Kaiserburg))] = AssetTexts.Name(locale, FranconiasHistoricBuildings.Kaiserburg.SitePlan.Title),
                    [GetOptionDescLocaleID(nameof(Callenberg))] = details
                };
                foreach (var text in AssetTexts.For(locale)) entries.Add(text.Key, text.Value);
                AddVisitorLabels(entries, de);
                var source = new MemorySource(entries);
                manager.AddSource(locale, source);
                sources.Add(locale, source);
            }
            RegisterInOptionsUI();
        }

        internal void Unregister()
        {
            try { UnregisterInOptionsUI(); }
            finally
            {
                var manager = GameManager.instance?.localizationManager;
                foreach (var pair in sources) manager?.RemoveSource(pair.Key, pair.Value);
                sources.Clear();
            }
        }
    }
}
