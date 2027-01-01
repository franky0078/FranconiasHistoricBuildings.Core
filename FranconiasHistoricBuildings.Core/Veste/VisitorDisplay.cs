using System;
using System.Collections.Generic;
using System.Reflection;
using Colossal.Logging;
using Colossal.UI.Binding;
using Game.Common;
using Game.Prefabs;
using Game.UI.InGame;
using Unity.Entities;

namespace FranconiasHistoricBuildings.Veste
{
    internal sealed class VisitorDisplay : ISectionSource, IDisposable
    {
        private readonly SelectedInfoUISystem info;
        private readonly PrefabSystem prefabs;
        private readonly BuildingPrefab building;
        private readonly ParkVisitorsSection original;
        private readonly List<ISectionSource> sections;
        private readonly Func<ParkVisitorsSection, int> readCount, readCapacity;
        private readonly Action<ParkVisitorsSection, int> setCount;
        private readonly ILog log;
        private bool dirty = true, failed, disposed;
        private int lastId, lastBase, lastShown;
        private DateTime lastUpdate;

        internal string Status
        {
            get
            {
                if (failed || disposed || !sections.Contains(this)) return "Besucheranzeige · Spielstandard oder andere Mod";
                string text = "Besucheranzeige · Hofzählung aktiv";
                if (lastUpdate == default) return text + " · noch keine Abfrage in dieser Stadt";
                return text + Environment.NewLine +
                    $"Letzte Abfrage {lastUpdate:HH:mm:ss} · Veste {lastId} · Eingangswert {lastBase} · Anzeige {lastShown}";
            }
        }

        private VisitorDisplay(SelectedInfoUISystem panel, List<ISectionSource> list, PrefabSystem system,
            BuildingPrefab castle, ParkVisitorsSection section, ILog logger)
        {
            info = panel;
            sections = list;
            prefabs = system;
            building = castle;
            original = section;
            log = logger;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            PropertyInfo Property(string name) => typeof(ParkVisitorsSection).GetProperty(name, flags)
                ?? throw new MissingMemberException(typeof(ParkVisitorsSection).Name, name);
            Func<ParkVisitorsSection, int> Getter(string name) =>
                (Func<ParkVisitorsSection, int>)Property(name).GetGetMethod(true).CreateDelegate(typeof(Func<ParkVisitorsSection, int>));
            readCount = Getter("currentVisitors");
            readCapacity = Getter("visitorCapacity");
            setCount = (Action<ParkVisitorsSection, int>)Property("currentVisitors").GetSetMethod(true)
                .CreateDelegate(typeof(Action<ParkVisitorsSection, int>));
        }

        internal static VisitorDisplay Attach(PrefabSystem prefabs, BuildingPrefab building, ILog log)
        {
            try
            {
                var panel = prefabs.World.GetOrCreateSystemManaged<SelectedInfoUISystem>();
                var section = prefabs.World.GetExistingSystemManaged<ParkVisitorsSection>();
                var field = typeof(SelectedInfoUISystem).GetField("m_MiddleSections", BindingFlags.Instance | BindingFlags.NonPublic);
                if (section == null || !(field?.GetValue(panel) is List<ISectionSource> list))
                    throw new InvalidOperationException("CS2-Besucherabschnitt fehlt.");
                var display = new VisitorDisplay(panel, list, prefabs, building, section, log);
                // Nach dem Parkabschnitt laufen, damit Callenberg seinen eigenen Abschnitt weiter benutzen kann.
                panel.RequestUpdate();
                panel.AddMiddleSection(display);
                return display;
            }
            catch (Exception ex)
            {
                log.Warn("Hofzählung im Infofenster nicht verfügbar. " + ex.Message);
                return null;
            }
        }

        public void RequestUpdate() => dirty = true;

        public void PerformUpdate()
        {
            if (failed || disposed || !dirty) return;
            dirty = false;
            try
            {
                Entity e = info.selectedEntity;
                if (e == Entity.Null || !original.visible || readCapacity(original) <= 0 ||
                    !prefabs.TryGetEntity(building, out var key) || key == Entity.Null || info.selectedPrefab != key) return;
                var em = info.EntityManager;
                if (!em.Exists(e) || em.HasComponent<Deleted>(e) || !em.HasComponent<PrefabRef>(e) ||
                    em.GetComponentData<PrefabRef>(e).m_Prefab != key) return;
                int current = readCount(original);
                int visitors = ParkVisitorCounter.Count(prefabs.World, e, current);
                if (visitors != current) setCount(original, visitors);
                lastId = e.Index;
                lastBase = current;
                lastShown = visitors;
                lastUpdate = DateTime.Now;
            }
            catch (Exception ex)
            {
                failed = true;
                log.Warn("Hofzählung für diese Sitzung ausgesetzt. " + ex.Message);
            }
        }

        public void Write(IJsonWriter writer) => writer.WriteNull();

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            sections.Remove(this);
            ParkVisitorCounter.Reset();
            if (info.World != null && info.World.IsCreated) info.RequestUpdate();
        }
    }
}
