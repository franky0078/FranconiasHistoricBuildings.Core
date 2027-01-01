using System;
using System.Collections.Generic;
using Colossal.Logging;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Rendering;
using Game.SceneFlow;
using Unity.Entities;
using Unity.Mathematics;
using B = Game.Buildings;
using Clock = Game.Simulation.TimeSystem;
using Groups = Colossal.Rendering.NativeBatchGroups<Game.Rendering.CullingData, Game.Rendering.GroupData, Game.Rendering.BatchData, Game.Rendering.InstanceData>;
using Instances = Colossal.Rendering.NativeBatchInstances<Game.Rendering.CullingData, Game.Rendering.GroupData, Game.Rendering.BatchData, Game.Rendering.InstanceData>;

namespace FranconiasHistoricBuildings.Veste
{
    public partial class NightWindows : GameSystemBase
    {
        private struct Target
        {
            public Entity Instance;
            public int Group, Property, Index, Merge;
            public float3 Levels;
        }

        private readonly List<Target> targets = new List<Target>(4);
        private readonly WindowOverrides overrides = new();
        private bool restore;
        private PrefabSystem prefabs;
        private BatchManagerSystem batches;
        private LightingSystem lighting;
        private Clock clock;
        private float2 lastLight;
        private RenderPrefab windows;
        private Entity mesh;
        private ILog log;
        private bool failed;
        private int buildingStateId, inverseTransformId;
        private int lastCount;
        private bool lastNight;
        internal string Summary => failed ? "Nachtsteuerung unterbrochen. Bitte das Mod-Protokoll prüfen." :
            windows == null ? "Nachtsteuerung für dieses Modell inaktiv." :
            $"Fenster nur nachts · letzter Bildaufbau {(lastNight ? "Nacht" : "außerhalb der Nacht")} · erfasste Darstellungen {lastCount}" +
            (lastNight && lastCount > 0 ? (lastLight.y > 0f ?
                $" · Fenstermuster {lastLight.x:F5} · Lichtschwelle {lastLight.y:F3}" : " · Fenster aus") : "");

        protected override void OnCreate()
        {
            base.OnCreate();
            prefabs = World.GetOrCreateSystemManaged<PrefabSystem>();
            batches = World.GetOrCreateSystemManaged<BatchManagerSystem>();
            lighting = World.GetOrCreateSystemManaged<LightingSystem>();
            clock = World.GetOrCreateSystemManaged<Clock>();
            buildingStateId = UnityEngine.Shader.PropertyToID("colossal_BuildingState");
            inverseTransformId = UnityEngine.Shader.PropertyToID("unity_WorldToObject");
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            overrides.Clear();
            targets.Clear();
            restore = false;
            windows = null;
        }

        internal void Bind(BuildingPrefab building, ILog logger)
        {
            targets.Clear();
            lastCount = 0;
            lastNight = false;
            log = logger;
            failed = false;
            restore = building == null && windows != null && overrides.HasChanges;
            if (restore) return;
            mesh = Entity.Null;
            windows = null;
            if (building?.m_Meshes == null) return;
            foreach (var slot in building.m_Meshes)
            {
                if (slot?.m_Mesh is RenderPrefab model && model.name == SitePlan.Model + " Mesh")
                {
                    windows = model;
                    break;
                }
            }
        }

        private bool GetBuffers(out Groups groups, out Instances instances)
        {
            groups = batches.GetNativeBatchGroups(true, out var groupJobs);
            instances = batches.GetNativeBatchInstances(false, out var instanceJobs);
            groupJobs.Complete();
            instanceJobs.Complete();
            return groups.IsCreated && instances.IsCreated;
        }

        private bool Accept(Groups groups, int id, int merge, out int property)
        {
            property = -1;
            if ((uint)id >= (uint)groups.GetGroupCount() || !groups.IsValidGroup(id)) return false;
            var group = groups.GetGroupData(id);
            if (!group.GetPropertyIndex((int)ObjectProperty.BuildingState, out property)) return false;
            int own = id;
            if (merge >= 0)
            {
                if (merge >= groups.GetMergedGroupCount(id)) return false;
                own = groups.GetMergedGroupIndex(id, merge);
                if ((uint)own >= (uint)groups.GetGroupCount() || !groups.IsValidGroup(own)) return false;
            }
            if (groups.GetGroupData(own).m_Mesh != mesh) return false;
            var layout = groups.GetGroupPropertyAccessor(id);
            if ((uint)property >= (uint)layout.PropertyCount || layout.GetPropertyName(property) != buildingStateId)
                return false;
            // GetPropertyValue prüft zusätzlich die Änderungsmaske der inversen Transformation.
            for (int i = 0; i < layout.PropertyCount; i++)
                if (layout.GetPropertyName(i) == inverseTransformId) return true;
            return false;
        }

        private float3 NightLevels(Entity e, LightingSystem.State phase, NightTime time)
        {
            var em = EntityManager;
            if (em.HasComponent<Game.Tools.Temp>(e))
            {
                var original = em.GetComponentData<Game.Tools.Temp>(e).m_Original;
                if (original != Entity.Null && em.Exists(original)) e = original;
            }
            if (phase != LightingSystem.State.Night)
            {
                var daySeed = em.HasComponent<PseudoRandomSeed>(e) ? em.GetComponentData<PseudoRandomSeed>(e) : default;
                return WindowLight.Levels(phase, false, false, default, daySeed, time);
            }
            var source = e;
            bool destroyed = em.HasComponent<Destroyed>(e) || em.HasComponent<Deleted>(e);
            if (em.HasComponent<Owner>(e))
            {
                var owner = em.GetComponentData<Owner>(e).m_Owner;
                if (owner != Entity.Null && em.Exists(owner)) e = owner;
            }
            var seedEntity = em.HasComponent<PseudoRandomSeed>(e) ? e : source;
            var seed = em.HasComponent<PseudoRandomSeed>(seedEntity) ? em.GetComponentData<PseudoRandomSeed>(seedEntity) : default;
            bool powered = !em.HasComponent<B.Building>(e) ||
                (em.GetComponentData<B.Building>(e).m_Flags & B.BuildingFlags.Illuminated) != 0;
            bool inactive = destroyed || em.HasComponent<B.Abandoned>(e) || em.HasComponent<Destroyed>(e) || em.HasComponent<Deleted>(e);
            var presence = em.HasComponent<B.CitizenPresence>(e) ? em.GetComponentData<B.CitizenPresence>(e) : default;
            return WindowLight.Levels(phase, powered, inactive, presence, seed, time);
        }

        private void Write(Instances.ParallelInstanceWriter writer, Target t)
        {
            writer.GetPropertyValue<float4>(out var state, t.Group, t.Property, t.Index);
            if (overrides.Apply(t.Instance, ref state, t.Levels, restore))
                writer.SetPropertyValue(state, t.Group, t.Property, t.Index);
        }

        protected override void OnUpdate()
        {
            targets.Clear();
            lastCount = 0;
            if (windows == null || failed) return;
            var gm = GameManager.instance;
            if (gm == null || gm.isGameLoading || (gm.gameMode & GameMode.GameOrEditor) == 0) return;
            try
            {
                if (!prefabs.TryGetEntity(windows, out mesh) || !EntityManager.HasBuffer<BatchGroup>(mesh)) return;
                var list = EntityManager.GetBuffer<BatchGroup>(mesh, true);
                if (list.Length == 0 || !GetBuffers(out var groups, out var instances)) return;
                var sky = lighting.state;
                lastNight = sky == LightingSystem.State.Night;
                var time = lastNight ? new NightTime(clock.year, clock.daysPerYear, clock.normalizedDate, clock.normalizedTime) : default;
                lastLight = default;
                var writer = instances.AsParallelInstanceWriter();
                for (int j = 0; j < list.Length; j++)
                {
                    int id = list[j].m_GroupIndex;
                    if ((uint)id >= (uint)groups.GetGroupCount() || !groups.IsValidGroup(id)) continue;
                    int merge = groups.GetMergedGroupCount(id) == 0 ? -1 : list[j].m_MergeIndex;
                    if (!Accept(groups, id, merge, out int property) || instances.GetActiveIndex(id) < 0) continue;
                    int count = instances.GetInstanceCount(id);
                    for (int i = 0; i < count; i++)
                    {
                        if (instances.GetMergeIndex(id, i) != merge) continue;
                        var entity = instances.GetInstanceData(id, i).m_Entity;
                        if (entity == Entity.Null || !EntityManager.Exists(entity)) continue;
                        var t = new Target { Instance = entity, Group = id, Index = i, Property = property, Merge = merge,
                            Levels = restore ? default : NightLevels(entity, sky, time) };
                        if (lastLight.y == 0f && t.Levels.y > 0f) lastLight = t.Levels.xy;
                        // Änderungen vor der Berechnung des Uploadvolumens vormerken.
                        Write(writer, t);
                        if (!restore) targets.Add(t);
                        lastCount++;
                    }
                }
                if (restore)
                {
                    overrides.Clear();
                    windows = null;
                    restore = false;
                }
            }
            catch (Exception ex) { Stop(ex); }
        }

        internal void Finish()
        {
            if (targets.Count == 0 || failed) return;
            try
            {
                if (!GetBuffers(out var groups, out var instances)) return;
                var writer = instances.AsParallelInstanceWriter();
                foreach (var t in targets)
                {
                    if (!Accept(groups, t.Group, t.Merge, out int property) || property != t.Property ||
                        (uint)t.Index >= (uint)instances.GetInstanceCount(t.Group) ||
                        instances.GetMergeIndex(t.Group, t.Index) != t.Merge ||
                        instances.GetInstanceData(t.Group, t.Index).m_Entity != t.Instance) continue;
                    // CS2 kann den Wert zwischenzeitlich aufgrund der Umgebungshelligkeit neu gesetzt haben.
                    Write(writer, t);
                }
            }
            catch (Exception ex) { Stop(ex); }
            finally { targets.Clear(); }
        }

        private void Stop(Exception ex)
        {
            failed = true;
            targets.Clear();
            log?.Error(ex, "Nachtsteuerung für Veste Coburg pausiert. Das Spiel übernimmt die Beleuchtung.");
        }
    }

    public partial class FinishNightWindows : GameSystemBase
    {
        private NightWindows control;
        protected override void OnCreate()
        {
            base.OnCreate();
            control = World.GetOrCreateSystemManaged<NightWindows>();
        }
        protected override void OnUpdate() => control.Finish();
    }
}
