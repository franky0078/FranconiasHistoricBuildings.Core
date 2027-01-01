using System;
using Game.Prefabs;
using Game.UI.InGame;
using Unity.Entities;

namespace FranconiasHistoricBuildings
{
    // Ein Wert gehört Core nur so lange, wie er noch den zuletzt geschriebenen Stand hat.
    internal struct VisitorValue
    {
        private int original;
        private int? written;

        internal int Resolve(int current, int? requested)
        {
            if (written != current)
            {
                original = current;
                written = null;
            }
            if (!requested.HasValue)
            {
                written = null;
                return original;
            }
            written = requested.Value == original ? null : requested;
            return requested.Value;
        }
    }

    // Nur Komponenten der geladenen ECS-Vorlage im Stadtspiel ändern. Das bearbeitbare
    // BuildingPrefab, einzelne Besucherpuffer und der Hofplan bleiben unangetastet.
    internal sealed class VisitorOverrides
    {
        private PrefabSystem prefabs;
        private BuildingPrefab building;
        private Entity entity;
        private VisitorValue capacity, attraction;
        private (int? Capacity, int? Attraction) last;
        private float checkAt;
        private bool retry, warned;

        internal void Bind(PrefabSystem system, BuildingPrefab asset)
        {
            prefabs = system;
            building = asset;
        }

        internal void Sync((int? Capacity, int? Attraction) requested)
        {
            if (prefabs == null || building == null) return;
            bool changed = requested != last;
            if (!changed && !retry && requested == (null, null)) return;
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (!changed && now < checkAt) return;
            last = requested;
            checkAt = now + 2f;
            try
            {
                // CS2 kann die Vorlagen-Entity beim Laden noch austauschen.
                if (!prefabs.TryGetEntity(building, out var current) || !IsCurrent(current))
                {
                    retry = true;
                    return;
                }
                if (current != entity)
                {
                    Restore();
                    entity = current;
                }
                else if (!changed && !retry) return;
                retry = !Apply(requested);
                if (retry && !warned) Mod.Log.Warn($"{building.name} · Besucherkapazität oder Attraktivität fehlt. Erneute Prüfung folgt.");
                warned = retry;
            }
            catch (Exception ex)
            {
                if (!warned) Mod.Log.Warn("Besucherwerte konnten nicht gesetzt werden. " + ex.Message);
                retry = warned = true;
            }
        }

        private bool IsCurrent(Entity key) => key != Entity.Null && prefabs.EntityManager.Exists(key) &&
            !prefabs.EntityManager.HasComponent<Game.Common.Deleted>(key) &&
            prefabs.TryGetPrefab<BuildingPrefab>(key, out var asset) && ReferenceEquals(asset, building);

        private bool Apply((int? Capacity, int? Attraction) requested)
        {
            var em = prefabs.EntityManager;
            bool changed = false, complete = true;
            if (em.HasComponent<VisitLocationData>(entity))
            {
                var data = em.GetComponentData<VisitLocationData>(entity);
                var next = capacity;
                int value = next.Resolve(data.m_Capacity, requested.Capacity);
                if (value != data.m_Capacity)
                {
                    data.m_Capacity = value;
                    em.SetComponentData(entity, data);
                    changed = true;
                }
                capacity = next;
            }
            else if (requested.Capacity.HasValue) complete = false;
            if (em.HasComponent<AttractionData>(entity))
            {
                var data = em.GetComponentData<AttractionData>(entity);
                var next = attraction;
                int value = next.Resolve(data.m_Attractiveness, requested.Attraction);
                if (value != data.m_Attractiveness)
                {
                    data.m_Attractiveness = value;
                    em.SetComponentData(entity, data);
                    changed = true;
                }
                attraction = next;
            }
            else if (requested.Attraction.HasValue) complete = false;
            if (changed) prefabs.World.GetExistingSystemManaged<SelectedInfoUISystem>()?.RequestUpdate();
            return complete;
        }

        private void Restore()
        {
            if (prefabs?.World?.IsCreated == true && IsCurrent(entity)) Apply(default);
            entity = Entity.Null;
            capacity = attraction = default;
        }

        internal void Release()
        {
            try { Restore(); }
            catch (Exception ex) { Mod.Log.Warn("Besucherwerte konnten nicht zurückgesetzt werden. " + ex.Message); }
            finally
            {
                prefabs = null;
                building = null;
                entity = Entity.Null;
                capacity = attraction = default;
                last = default;
                retry = warned = false;
                checkAt = 0;
            }
        }
    }
}
