using System;
using System.Collections.Generic;
using Game.Settings;
using Game.UI;
using ImperialPlan = FranconiasHistoricBuildings.Kaiserburg.SitePlan;
using PalacePlan = FranconiasHistoricBuildings.Ehrenburg.SitePlan;
using CastlePlan = FranconiasHistoricBuildings.Callenberg.SitePlan;
using FortressPlan = FranconiasHistoricBuildings.Veste.SitePlan;

namespace FranconiasHistoricBuildings
{
    public sealed partial class CoreSettings
    {
        private const string VisitorsTab = "Visitors", CastleGroup = "Castle", FortressGroup = "Fortress", PalaceGroup = "Palace",
            ImperialGroup = "Imperial";
        private const int MaxCapacity = 1000, MaxAttraction = 200;
        private int imperialCapacity, imperialAttraction;
        private bool useImperialCapacity, useImperialAttraction;
        private int palaceCapacity, palaceAttraction, castleCapacity, castleAttraction, fortressCapacity, fortressAttraction;
        private bool usePalaceCapacity, usePalaceAttraction, useCastleCapacity, useCastleAttraction, useFortressCapacity, useFortressAttraction;

        private void SetOverride(ref bool field, bool value)
        {
            if (field == value) return;
            field = value;
            ++revision;
        }

        [SettingsUISection(VisitorsTab, CastleGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideCallenbergCapacity
        {
            get => useCastleCapacity;
            set => SetOverride(ref useCastleCapacity, value);
        }

        [SettingsUISection(VisitorsTab, CastleGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(CastleCapacityDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 1, max = MaxCapacity, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int CallenbergCapacity
        {
            get => castleCapacity;
            set => castleCapacity = Math.Max(1, Math.Min(MaxCapacity, value));
        }

        [SettingsUISection(VisitorsTab, CastleGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideCallenbergAttractiveness
        {
            get => useCastleAttraction;
            set => SetOverride(ref useCastleAttraction, value);
        }

        [SettingsUISection(VisitorsTab, CastleGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(CastleAttractionDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 0, max = MaxAttraction, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int CallenbergAttractiveness
        {
            get => castleAttraction;
            set => castleAttraction = Math.Max(0, Math.Min(MaxAttraction, value));
        }

        [SettingsUISection(VisitorsTab, CastleGroup)]
        [SettingsUIButton]
        public bool ResetCallenberg
        {
            set { ResetVisitors(false); ApplyAndSave(); }
        }

        [SettingsUISection(VisitorsTab, FortressGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideVesteCapacity
        {
            get => useFortressCapacity;
            set => SetOverride(ref useFortressCapacity, value);
        }

        [SettingsUISection(VisitorsTab, FortressGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(FortressCapacityDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 1, max = MaxCapacity, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int VesteCapacity
        {
            get => fortressCapacity;
            set => fortressCapacity = Math.Max(1, Math.Min(MaxCapacity, value));
        }

        [SettingsUISection(VisitorsTab, FortressGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideVesteAttractiveness
        {
            get => useFortressAttraction;
            set => SetOverride(ref useFortressAttraction, value);
        }

        [SettingsUISection(VisitorsTab, FortressGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(FortressAttractionDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 0, max = MaxAttraction, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int VesteAttractiveness
        {
            get => fortressAttraction;
            set => fortressAttraction = Math.Max(0, Math.Min(MaxAttraction, value));
        }

        [SettingsUISection(VisitorsTab, FortressGroup)]
        [SettingsUIButton]
        public bool ResetVeste
        {
            set { ResetVisitors(true); ApplyAndSave(); }
        }

        [SettingsUISection(VisitorsTab, PalaceGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideEhrenburgCapacity
        {
            get => usePalaceCapacity;
            set => SetOverride(ref usePalaceCapacity, value);
        }

        [SettingsUISection(VisitorsTab, PalaceGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(PalaceCapacityDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 1, max = MaxCapacity, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int EhrenburgCapacity
        {
            get => palaceCapacity;
            set => palaceCapacity = Math.Max(1, Math.Min(MaxCapacity, value));
        }

        [SettingsUISection(VisitorsTab, PalaceGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideEhrenburgAttractiveness
        {
            get => usePalaceAttraction;
            set => SetOverride(ref usePalaceAttraction, value);
        }

        [SettingsUISection(VisitorsTab, PalaceGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(PalaceAttractionDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 0, max = MaxAttraction, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int EhrenburgAttractiveness
        {
            get => palaceAttraction;
            set => palaceAttraction = Math.Max(0, Math.Min(MaxAttraction, value));
        }

        [SettingsUISection(VisitorsTab, PalaceGroup)]
        [SettingsUIButton]
        public bool ResetEhrenburg
        {
            set { ResetPalaceVisitors(); ApplyAndSave(); }
        }

        public bool PalaceCapacityDisabled() => !OverrideEhrenburgCapacity;
        public bool PalaceAttractionDisabled() => !OverrideEhrenburgAttractiveness;

        private void ResetPalaceVisitors()
        {
            OverrideEhrenburgCapacity = OverrideEhrenburgAttractiveness = false;
            EhrenburgCapacity = PalacePlan.Capacity;
            EhrenburgAttractiveness = PalacePlan.Attractiveness;
            ++revision;
        }

        [SettingsUISection(VisitorsTab, ImperialGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideKaiserburgCapacity
        {
            get => useImperialCapacity;
            set => SetOverride(ref useImperialCapacity, value);
        }

        [SettingsUISection(VisitorsTab, ImperialGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(ImperialCapacityDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 1, max = MaxCapacity, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int KaiserburgCapacity
        {
            get => imperialCapacity;
            set => imperialCapacity = Math.Max(1, Math.Min(MaxCapacity, value));
        }

        [SettingsUISection(VisitorsTab, ImperialGroup)]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        public bool OverrideKaiserburgAttractiveness
        {
            get => useImperialAttraction;
            set => SetOverride(ref useImperialAttraction, value);
        }

        [SettingsUISection(VisitorsTab, ImperialGroup)]
        [SettingsUIDisableByCondition(typeof(CoreSettings), nameof(ImperialAttractionDisabled))]
        [SettingsUIValueVersion(typeof(CoreSettings), nameof(StatusVersion))]
        [SettingsUISlider(min = 0, max = MaxAttraction, step = 1, scalarMultiplier = 1, unit = Unit.kInteger)]
        public int KaiserburgAttractiveness
        {
            get => imperialAttraction;
            set => imperialAttraction = Math.Max(0, Math.Min(MaxAttraction, value));
        }

        [SettingsUISection(VisitorsTab, ImperialGroup)]
        [SettingsUIButton]
        public bool ResetKaiserburg
        {
            set { ResetImperialVisitors(); ApplyAndSave(); }
        }

        public bool ImperialCapacityDisabled() => !OverrideKaiserburgCapacity;
        public bool ImperialAttractionDisabled() => !OverrideKaiserburgAttractiveness;

        private void ResetImperialVisitors()
        {
            OverrideKaiserburgCapacity = OverrideKaiserburgAttractiveness = false;
            KaiserburgCapacity = ImperialPlan.Capacity;
            KaiserburgAttractiveness = ImperialPlan.Attractiveness;
            ++revision;
        }

        public bool CastleCapacityDisabled() => !OverrideCallenbergCapacity;
        public bool CastleAttractionDisabled() => !OverrideCallenbergAttractiveness;
        public bool FortressCapacityDisabled() => !OverrideVesteCapacity;
        public bool FortressAttractionDisabled() => !OverrideVesteAttractiveness;

        private void SetVisitorDefaults()
        {
            ResetVisitors(true);
            ResetPalaceVisitors();
            ResetImperialVisitors();
            OverrideCallenbergCapacity = OverrideCallenbergAttractiveness = true;
            CallenbergCapacity = CastlePlan.Capacity;
            CallenbergAttractiveness = CastlePlan.Attractiveness;
        }

        internal void UpgradeVisitorDefaults()
        {
            // 0.4.0 speicherte beim Zurücksetzen den alten Vorlagenwert im inaktiven Regler.
            if (!OverrideCallenbergCapacity && CallenbergCapacity == 120)
                CallenbergCapacity = CastlePlan.Capacity;
            if (!OverrideKaiserburgCapacity && KaiserburgCapacity == 240)
                KaiserburgCapacity = ImperialPlan.Capacity;
        }

        private void ResetVisitors(bool fortress)
        {
            if (fortress)
            {
                OverrideVesteCapacity = OverrideVesteAttractiveness = false;
                VesteCapacity = FortressPlan.Capacity;
                VesteAttractiveness = FortressPlan.Attractiveness;
            }
            else
            {
                OverrideCallenbergCapacity = OverrideCallenbergAttractiveness = false;
                CallenbergCapacity = CastlePlan.Capacity;
                CallenbergAttractiveness = CastlePlan.Attractiveness;
            }
            ++revision;
        }

        internal (int? Capacity, int? Attraction) VisitorValues(Profile profile)
        {
            if (!CoreEnabled) return default;
            if (profile is FranconiasHistoricBuildings.Kaiserburg.ImperialCastle)
                return (OverrideKaiserburgCapacity ? KaiserburgCapacity : null,
                    OverrideKaiserburgAttractiveness ? KaiserburgAttractiveness : null);
            if (profile is FranconiasHistoricBuildings.Ehrenburg.Palace)
                return (OverrideEhrenburgCapacity ? EhrenburgCapacity : null,
                    OverrideEhrenburgAttractiveness ? EhrenburgAttractiveness : null);
            if (profile is Veste.Fortress)
                return (OverrideVesteCapacity ? VesteCapacity : null,
                    OverrideVesteAttractiveness ? VesteAttractiveness : null);
            return (OverrideCallenbergCapacity ? CallenbergCapacity : null,
                OverrideCallenbergAttractiveness ? CallenbergAttractiveness : null);
        }

        private void AddVisitorLabels(Dictionary<string, string> entries, bool de)
        {
            entries[GetOptionTabLocaleID(VisitorsTab)] = de ? "Besucher" : "Visitors";
            entries[GetOptionGroupLocaleID(ImperialGroup)] = entries[GetOptionLabelLocaleID(nameof(Kaiserburg))];
            entries[GetOptionGroupLocaleID(PalaceGroup)] = entries[GetOptionLabelLocaleID(nameof(Ehrenburg))];
            entries[GetOptionGroupLocaleID(CastleGroup)] = entries[GetOptionLabelLocaleID(nameof(Callenberg))];
            entries[GetOptionGroupLocaleID(FortressGroup)] = entries[GetOptionLabelLocaleID(nameof(Veste))];
            void Label(string property, string title, string description)
            {
                entries[GetOptionLabelLocaleID(property)] = title;
                entries[GetOptionDescLocaleID(property)] = description;
            }
            foreach (var name in new[] { nameof(Callenberg), nameof(Veste), nameof(Ehrenburg), nameof(Kaiserburg) })
            {
                Label("Override" + name + "Capacity", de ? "Besucherkapazität überschreiben" : "Override visitor capacity",
                    de ? "Gilt bei aktivem Core für alle Exemplare dieses Gebäudes in der Stadt. Ausgeschaltet gilt der Wert der Vorlage."
                       : "Applies to all instances in the city while Core is enabled. Turn off to use the asset value.");
                Label(name + "Capacity", de ? "Maximale Besucherzahl" : "Visitor capacity",
                    de ? "Kapazität für die Besuchsplanung. Anwesende Gäste bleiben. Zusätzlich gezählte Personen im Freien können die Anzeige erhöhen."
                       : "Capacity for visit planning. Existing visitors stay. Additional outdoor visitors can raise the displayed total.");
                Label("Override" + name + "Attractiveness", de ? "Attraktivität überschreiben" : "Override attractiveness",
                    de ? "Ändert die Grundattraktivität unabhängig von der Besucherkapazität. Ausgeschaltet gilt der Wert der Vorlage."
                       : "Set base attractiveness independently of capacity. Turn off to use the asset value.");
                Label(name + "Attractiveness", de ? "Attraktivität" : "Attractiveness",
                    de ? "Grundwert vor Einflüssen der Umgebung. Änderungen wirken beim nächsten Simulationsdurchlauf."
                       : "Base value before local modifiers. Changes take effect when the simulation recalculates it.");
                Label("Reset" + name, de ? "Auf Asset-Standard zurücksetzen" : "Restore asset defaults",
                    de ? "Schaltet beide Anpassungen für dieses Gebäude aus. Die anderen Gebäude und Hofziele bleiben unverändert."
                       : "Disable both overrides for this building. Other buildings and courtyard targets are unaffected.");
            }
        }
    }
}
