using System;
using System.Collections.Generic;
using Colossal.Core;
using Colossal.Logging;
using Colossal.IO.AssetDatabase;
using System.IO;
using Colossal.Serialization.Entities;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using Unity.Collections;
using Unity.Entities;
using Key = Colossal.Hash128;
using V = FranconiasHistoricBuildings.Veste;
using C = FranconiasHistoricBuildings.Callenberg;

namespace FranconiasHistoricBuildings
{
    internal abstract class Profile
    {
        internal readonly string Legacy;
        internal readonly Key Id;
        internal readonly string Mesh;
        internal readonly VisitorOverrides Visitors = new();
        private IDisposable section;

        protected Profile(string legacy, string guid, string model)
        {
            Legacy = legacy;
            Id = Key.Parse(guid);
            Mesh = model + " Mesh";
        }

        internal bool Accept(Key id, string model, bool legacy) => !legacy && Id.Equals(id) && Mesh == model;
        internal abstract CourtPlan OpenCourt(int side);
        internal abstract void Register(UpdateSystem updates);
        protected abstract IDisposable Attach(PrefabSystem prefabs, BuildingPrefab building, int side);
        protected abstract void Unbind();

        protected abstract bool RoutingActive { get; }

        internal AssetStatus Bind(PrefabSystem prefabs, BuildingPrefab building)
        {
            if (!building.TryGet<ObjectSubNets>(out var nets) || nets.m_SubNets == null ||
                nets.m_SubNets.Length == 0 || nets.m_SubNets[0] == null) return AssetStatus.Partial;
            section = Attach(prefabs, building, Network.Side(nets.m_SubNets));
            return section != null && RoutingActive ? AssetStatus.Active : AssetStatus.Partial;
        }

        internal void Release()
        {
            Visitors.Release();
            var old = section;
            section = null;
            try { old?.Dispose(); }
            finally { Unbind(); }
        }
    }

    public sealed class Mod : IMod
    {
        internal static string Version { get; } = typeof(Mod).Assembly.GetName().Version.ToString(3);
        internal static ILog Log => LogManager.GetLogger("FranconiasHistoricBuildings.Core").SetShowsErrorsInUI(false);
        private PrefabSystem prefabs;
        private Profile[] profiles;
        private CourtEditor editor;
        private CoreSettings settings;
        private Guid? updater;
        private bool enabled;
        private GameMode loadedMode;
        private int? parkVersion;
        private float nextCheck;

        internal static Profile[] Catalog() => new Profile[] { new V.Fortress(), new C.Castle(), new Ehrenburg.Palace(), new Kaiserburg.ImperialCastle() };

        public void OnLoad(UpdateSystem updates)
        {
            Log.Info($"Franconias Historic Buildings – Core {Version} geladen.");
            prefabs = updates.World.GetOrCreateSystemManaged<PrefabSystem>();
            try
            {
                settings = new CoreSettings(this);
                try { AssetDatabase.global.LoadSettings(CoreSettings.Id, settings, new CoreSettings(this)); }
                catch (Exception ex)
                {
                    settings.SetDefaults();
                    Log.Warn("Core verwendet die Standardeinstellungen. " + ex.Message);
                }
                settings.UpgradeVisitorDefaults();
                settings.Register();
                updater = MainThreadDispatcher.RegisterUpdater(PollOptions);
            }
            catch (Exception ex) { Log.Warn("Core-Optionen konnten nicht geladen werden. " + ex.Message); }
            var ready = new List<Profile>();
            foreach (var profile in Catalog())
            {
                try
                {
                    profile.Register(updates);
                    ready.Add(profile);
                }
                catch (Exception ex)
                {
                    Clear(profile);
                    settings?.Report(profile, AssetStatus.Error);
                    Log.Warn($"Profil {profile.Mesh} konnte nicht starten. {ex.Message}");
                }
            }
            profiles = ready.ToArray();
            try
            {
                updates.UpdateAt<CourtEditor>(SystemUpdatePhase.ToolUpdate);
                editor = updates.World.GetOrCreateSystemManaged<CourtEditor>();
                if (GameManager.instance.modManager.TryGetExecutableAsset(this, out ExecutableAsset file))
                    editor.MapFolder = Path.Combine(Path.GetDirectoryName(file.path), "UI~");
            }
            catch (Exception ex) { Log.Warn("Hofeditor konnte nicht starten. " + ex.Message); }
            GameManager.instance.onGamePreload += BeforeLoad;
            GameManager.instance.onGameLoadingComplete += Loaded;
            if (!GameManager.instance.isGameLoading) Loaded(default, GameManager.instance.gameMode);
        }

        private static bool LegacyActive(string name)
        {
            foreach (var mod in GameManager.instance.modManager)
            {
                if (!mod.isLoaded || mod.instances == null) continue;
                foreach (var instance in mod.instances)
                    if (instance?.GetType().Assembly.GetName().Name == name) return true;
            }
            return false;
        }

        private void BeforeLoad(Purpose purpose, GameMode mode)
        {
            loadedMode = GameMode.None;
            if (profiles != null) foreach (var profile in profiles) profile.Visitors.Release();
        }

        private void Loaded(Purpose purpose, GameMode mode)
        {
            loadedMode = mode;
            ApplyMode(true);
        }

        // Keine ECS- oder UI-Eingriffe im Settings-Setter. Auch bei pausierter Simulation
        // erst auf dem Hauptthread und nach Abschluss eines Ladevorgangs umschalten.
        private void PollOptions()
        {
            var gm = GameManager.instance;
            if (profiles == null || gm == null || gm.isGameLoading || loadedMode != gm.gameMode ||
                prefabs?.World?.IsCreated != true) return;
            if (ApplyMode(false))
            {
                Log.Info(enabled ? "Core eingeschaltet." : "Core ausgeschaltet.");
                return;
            }
            if (enabled && loadedMode == GameMode.Game)
            {
                foreach (var profile in profiles) profile.Visitors.Sync(settings.VisitorValues(profile));
                return;
            }
            // Bei ausgeschaltetem Core bleibt die reine Vorlagenerkennung verfügbar.
            if (loadedMode != GameMode.MainMenu && (enabled || (loadedMode & GameMode.GameOrEditor) == 0)) return;
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < nextCheck) return;
            nextCheck = now + 1f;
            int version = prefabs.EntityManager.GetComponentOrderVersion<ParkData>();
            if (parkVersion != version) Scan();
        }

        private bool ApplyMode(bool reload)
        {
            bool next = settings?.CoreEnabled ?? true;
            if (profiles == null || (!reload && enabled == next)) return false;
            Release();
            enabled = next;
            parkVersion = null;
            foreach (var profile in profiles) settings?.Report(profile, AssetStatus.Waiting);
            if (loadedMode == GameMode.Editor && enabled && editor != null)
            {
                try { editor.Begin(Scan, profiles); }
                catch (Exception ex)
                {
                    foreach (var profile in profiles) settings?.Report(profile, AssetStatus.Error);
                    Log.Warn("Hofeditor konnte nicht geöffnet werden. " + ex.Message);
                }
            }
            else if (loadedMode == GameMode.Game || loadedMode == GameMode.Editor || loadedMode == GameMode.MainMenu) Scan();
            return true;
        }

        private void Scan()
        {
            try { Activate(); }
            catch (Exception ex)
            {
                foreach (var profile in profiles) settings?.Report(profile, AssetStatus.Error);
                Log.Warn("Gebäudeerkennung ausgesetzt. " + ex.Message);
            }
        }

        private void Activate()
        {
            parkVersion = prefabs.EntityManager.GetComponentOrderVersion<ParkData>();
            var found = new Dictionary<Key, BuildingPrefab>();
            using (var query = prefabs.EntityManager.CreateEntityQuery(
                ComponentType.ReadOnly<PrefabData>(), ComponentType.ReadOnly<BuildingData>(),
                ComponentType.ReadOnly<ParkData>(), ComponentType.Exclude<Game.Common.Deleted>()))
            using (var entities = query.ToEntityArray(Allocator.Temp))
            {
                foreach (var entity in entities)
                {
                    if (!prefabs.TryGetPrefab<BuildingPrefab>(entity, out var building) ||
                        building == null || building.asset == null) continue;
                    var id = building.asset.id.guid;
                    // Bei zwei aktiven Kopien dieselbe Kennung überspringen.
                    found[id] = found.ContainsKey(id) ? null : building;
                }
            }
            foreach (var profile in profiles)
            {
                try
                {
                    var status = Connect(profile, found);
                    settings?.Report(profile, status);
                }
                catch (Exception ex)
                {
                    Clear(profile);
                    settings?.Report(profile, AssetStatus.Error);
                    Log.Warn($"Profil {profile.Mesh} übersprungen. {ex.Message}");
                }
            }
        }

        private AssetStatus Connect(Profile profile, Dictionary<Key, BuildingPrefab> found)
        {
            if (!found.TryGetValue(profile.Id, out var building)) return AssetStatus.Missing;
            if (building == null) return AssetStatus.Duplicate;
            bool legacy = LegacyActive(profile.Legacy);
            if (building.m_Meshes == null || building.m_Meshes.Length == 0 || building.m_Meshes[0]?.m_Mesh == null ||
                !profile.Accept(building.asset.id.guid, building.m_Meshes[0].m_Mesh.name, legacy))
                return legacy ? AssetStatus.Legacy : AssetStatus.WrongModel;
            if (!enabled) return AssetStatus.Off;
            if (loadedMode == GameMode.Editor)
                return editor != null && editor.Add(profile, building) ? AssetStatus.Editor : AssetStatus.NoEditor;
            if (loadedMode != GameMode.Game) return AssetStatus.Loaded;
            if (!prefabs.IsAvailable(building)) return AssetStatus.Unavailable;
            var status = profile.Bind(prefabs, building);
            if (settings != null)
            {
                profile.Visitors.Bind(prefabs, building);
                profile.Visitors.Sync(settings.VisitorValues(profile));
            }
            return status;
        }

        private static void Clear(Profile profile)
        {
            try { profile.Release(); }
            catch (Exception ex) { Log.Warn($"Profil {profile.Mesh} konnte nicht vollständig zurückgesetzt werden. {ex.Message}"); }
        }

        private void Release()
        {
            try { if (editor?.World?.IsCreated == true) editor.Close(); }
            catch (Exception ex) { Log.Warn("Hofeditor konnte nicht geschlossen werden. " + ex.Message); }
            if (profiles != null) foreach (var profile in profiles) Clear(profile);
        }

        public void OnDispose()
        {
            if (updater.HasValue) MainThreadDispatcher.UnregisterUpdater(updater.Value);
            updater = null;
            if (GameManager.instance != null)
            {
                GameManager.instance.onGamePreload -= BeforeLoad;
                GameManager.instance.onGameLoadingComplete -= Loaded;
            }
            Release();
            profiles = null;
            settings?.Unregister();
            settings = null;
        }
    }
}
