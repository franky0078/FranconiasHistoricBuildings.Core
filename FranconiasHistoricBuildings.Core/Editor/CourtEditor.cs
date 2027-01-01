using System;
using System.Collections.Generic;
using System.IO;
using Colossal.Serialization.Entities;
using Colossal.UI;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Rendering;
using Game.SceneFlow;
using Game.UI.Editor;
using Unity.Collections;
using Unity.Entities;
using O = Game.Objects;

namespace FranconiasHistoricBuildings
{
    internal struct CourtDiscovery
    {
        private int? version;
        private int attempts;
        private float retryAt;

        internal bool Due(float now, int parkVersion, bool missing, bool requested)
        {
            bool changed = version != parkVersion;
            version = parkVersion;
            if (!missing && !requested)
            {
                attempts = 0;
                return false;
            }
            if (changed || requested)
            {
                attempts = 5;
                retryAt = now;
            }
            if (attempts == 0 || now < retryAt) return false;
            // Nach einem Vorlagenwechsel können Wege und Marker zeitversetzt verfügbar sein.
            retryAt = now + .5f * (1 << (5 - attempts));
            --attempts;
            return true;
        }
    }

    public partial class CourtEditor : GameSystemBase
    {
        internal string MapFolder;
        private const string Host = "fhbcourts";
        private readonly Dictionary<Profile, EditorSession> sessions = new();
        private readonly Dictionary<Entity, EditorSession> overlays = new();
        private readonly HashSet<Profile> warned = new();
        private Profile[] profiles;
        private CourtDiscovery discovery;
        private PrefabSystem prefabs;
        private OverlayRenderSystem overlay;
        private EntityQuery buildings;
        private bool mounted;
        private Action discover;
        private float refreshAt;
        private BuildingPrefab selected;
        private bool scanFailed;

        protected override void OnCreate()
        {
            base.OnCreate();
            prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
            overlay = World.GetOrCreateSystemManaged<OverlayRenderSystem>();
            buildings = GetEntityQuery(ComponentType.ReadOnly<Game.Buildings.Building>(), ComponentType.ReadOnly<PrefabRef>(),
                ComponentType.ReadOnly<O.Transform>(), ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Game.Tools.Temp>());
        }

        internal void Begin(Action activate, Profile[] profiles)
        {
            this.profiles = profiles;
            discovery = default;
            scanFailed = false;
            discover = activate;
            refreshAt = 0;
            if (!Directory.Exists(MapFolder)) return;
            try
            {
                UIManager.defaultUISystem.AddHostLocation(Host, MapFolder, false);
                mounted = true;
            }
            catch (Exception ex) { Mod.Log.Warn("Hofplan wird als Wegenetz angezeigt. " + ex.Message); }
        }

        internal bool Add(Profile profile, BuildingPrefab asset)
        {
            if (sessions.TryGetValue(profile, out var previous) && ReferenceEquals(previous.Asset, asset)) return true;
            if (!asset.TryGet<ObjectSubNets>(out var nets) || nets.m_SubNets == null ||
                nets.m_SubNets.Length == 0 || nets.m_SubNets[0] == null) return false;
            var plan = profile.OpenCourt(Network.Side(nets.m_SubNets));
            if (!plan.ReadPathsAndStops(asset, out var curves, out var saved, out var reason) || saved.Count == 0)
            {
                if (warned.Add(profile)) Mod.Log.Warn(plan.Name + " · " + (reason ?? "Keine Hofzielmarker gefunden."));
                return false;
            }
            var current = plan.Load(saved, CourtPlan.DataRoot);
            if (current == null)
            {
                if (warned.Add(profile)) Mod.Log.Warn($"{plan.Name} · {saved.Count} Hofzielmarker passen zu keinem Hofplan.");
                return false;
            }
            if (curves.Length < plan.Links.Count)
                Mod.Log.Info($"{plan.Name} · {curves.Length} Wege für {plan.Links.Count} Profilabschnitte und {saved.Count} Hofziele erkannt.");
            var next = new EditorSession(asset, plan, current, () =>
            {
                World.GetExistingSystemManaged<EditorErrorPanelSystem>()?.OnPrefabModified();
                prefabs.UpdatePrefab(asset);
                asset.asset?.MarkDirty();
            });
            previous?.Dispose();
            sessions[profile] = next;
            warned.Remove(profile);
            return true;
        }

        private void Refresh(float now)
        {
            var inspector = World.GetExistingSystemManaged<EditorPanelUISystem>()?.activePanel as InspectorPanelSystem;
            var inspected = inspector?.selectedObject as BuildingPrefab;
            bool changed = !ReferenceEquals(inspected, selected);
            selected = inspected;
            bool request = false;
            foreach (var profile in profiles)
            {
                if (sessions.TryGetValue(profile, out var session) && !session.IsCurrent(prefabs))
                {
                    sessions.Remove(profile);
                    session.Dispose();
                    request = true;
                }
                if (changed && inspected != null && inspected.asset != null && profile.Id.Equals(inspected.asset.id.guid)
                    && !ReferenceEquals(session?.Asset, inspected)) request = true;
            }
            if (discovery.Due(now, EntityManager.GetComponentOrderVersion<ParkData>(), sessions.Count < profiles.Length, request))
                discover();
        }

        private void Scan(float now)
        {
            overlays.Clear();
            Refresh(now);
            if (sessions.Count == 0) return;
            var view = UIManager.defaultUISystem?.defaultUIView?.View;
            string locale = GameManager.instance.localizationManager.activeLocaleId ?? "en-US";
            bool german = locale.StartsWith("de", StringComparison.OrdinalIgnoreCase);
            foreach (var entry in sessions.Values)
            {
                entry.Locations.Clear();
                entry.Refresh(view, german);
                if (entry.Visible && entry.Asset != null && prefabs.TryGetEntity(entry.Asset, out var prefab))
                    overlays[prefab] = entry;
            }
            if (overlays.Count == 0) return;
            using var entities = buildings.ToEntityArray(Allocator.Temp);
            foreach (var e in entities)
                if (overlays.TryGetValue(EntityManager.GetComponentData<PrefabRef>(e).m_Prefab, out var entry))
                    entry.Locations.Add(e);
        }

        protected override void OnUpdate()
        {
            if (discover == null || GameManager.instance.gameMode != GameMode.Editor || GameManager.instance.isGameLoading) return;
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now >= refreshAt)
            {
                try
                {
                    Scan(now);
                    scanFailed = false;
                }
                catch (Exception ex)
                {
                    if (!scanFailed) Mod.Log.Warn("Hofeditor konnte nicht aktualisiert werden. " + ex.Message);
                    scanFailed = true;
                }
                refreshAt = now + .5f;
            }
            foreach (var session in sessions.Values)
            {
                session.Flush(prefabs);
                session.Draw(EntityManager, prefabs, overlay);
            }
        }

        internal void Close()
        {
            discover = null;
            selected = null;
            foreach (var session in sessions.Values) session.Dispose();
            sessions.Clear();
            overlays.Clear();
            profiles = null;
            warned.Clear();
            if (!mounted) return;
            mounted = false;
            try { UIManager.defaultUISystem?.RemoveHostLocation(Host, MapFolder); }
            catch (Exception ex) { Mod.Log.Warn("Hofkarten abmelden. " + ex.Message); }
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            Close();
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }
    }
}
