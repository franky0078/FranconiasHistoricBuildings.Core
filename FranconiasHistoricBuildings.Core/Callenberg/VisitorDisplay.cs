using System;
using System.Collections.Generic;
using System.Reflection;
using Colossal.UI.Binding;
using Game.Common;
using Game.Prefabs;
using Game.UI.InGame;
using Unity.Entities;
using B = Game.Buildings;

namespace FranconiasHistoricBuildings.Callenberg
{
    internal sealed class VisitorDisplay : ISectionSource, IDisposable
    {
        private readonly SelectedInfoUISystem info;
        private readonly List<ISectionSource> sections;
        private readonly ParkVisitorsSection original;
        private readonly PrefabSystem prefabs;
        private readonly List<Registration> castles = new();
        private Entity model, owner;
        private VisitorTotal count;
        private bool dirty = true, failed, disposed;
        private double next;

        private VisitorDisplay(SelectedInfoUISystem panel, List<ISectionSource> list,
            ParkVisitorsSection source, PrefabSystem system)
        {
            info = panel;
            sections = list;
            original = source;
            prefabs = system;
        }

        // CS2 hat nur einen Abschnitt für Parkbesucher. Die letzte Abmeldung gibt ihn zurück.
        private sealed class Registration : IDisposable
        {
            private VisitorDisplay display;
            internal readonly BuildingPrefab Castle;
            internal readonly Func<float, bool> CountsAtHeight;
            internal Registration(VisitorDisplay owner, BuildingPrefab asset, Func<float, bool> countsAtHeight)
            {
                display = owner;
                Castle = asset;
                CountsAtHeight = countsAtHeight;
                owner.castles.Add(this);
                owner.RequestUpdate();
            }

            public void Dispose()
            {
                if (display == null) return;
                display.castles.Remove(this);
                if (display.castles.Count == 0) display.Dispose();
                else display.RequestUpdate();
                display = null;
            }
        }

        // Der Standardabschnitt bleibt für Berechnung, Sichtbarkeit und Übersetzungen zuständig.
        internal static IDisposable Attach(PrefabSystem prefabs, BuildingPrefab castle, Func<float, bool> countsAtHeight)
        {
            try
            {
                if (castle == null) throw new InvalidOperationException("Schlossvorlage fehlt.");
                var panel = prefabs.World.GetOrCreateSystemManaged<SelectedInfoUISystem>();
                var field = typeof(SelectedInfoUISystem).GetField("m_MiddleSections", BindingFlags.Instance | BindingFlags.NonPublic);
                if (!(field?.GetValue(panel) is List<ISectionSource> list))
                    throw new InvalidOperationException("Die Liste der Gebäudedetails ist nicht verfügbar.");
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] is VisitorDisplay existing) return new Registration(existing, castle, countsAtHeight);
                    if (!(list[i] is ParkVisitorsSection source)) continue;
                    var display = new VisitorDisplay(panel, list, source, prefabs);
                    panel.RequestUpdate();
                    list[i] = display;
                    return new Registration(display, castle, countsAtHeight);
                }
                throw new InvalidOperationException("Der CS2-Abschnitt für Besucher fehlt.");
            }
            catch (Exception ex)
            {
                Mod.Log.Warn("Besucheranzeige bleibt im CS2-Standard. " + ex.Message);
                return null;
            }
        }

        public void RequestUpdate()
        {
            dirty = true;
            original.RequestUpdate();
        }

        public void PerformUpdate()
        {
            original.PerformUpdate();
            if (!dirty || failed || disposed) return;
            dirty = false;
            var selected = info.selectedEntity;
            if (selected == Entity.Null || !original.visible)
            {
                owner = Entity.Null;
                return;
            }
            try
            {
                // CS2 ersetzt die Vorlagen-Entity nach dem Einrichten der Hofwege zeitversetzt.
                var current = Entity.Null;
                Registration selectedCastle = null;
                foreach (var castle in castles)
                    if (prefabs.TryGetEntity(castle.Castle, out var candidate) && candidate == info.selectedPrefab)
                    {
                        current = candidate;
                        selectedCastle = castle;
                        break;
                    }
                if (current == Entity.Null || selectedCastle == null)
                {
                    owner = Entity.Null;
                    return;
                }
                if (model != current)
                {
                    model = current;
                    owner = Entity.Null;
                }
                var em = info.EntityManager;
                if (info.selectedPrefab != model || !em.Exists(selected) || em.HasComponent<Deleted>(selected) ||
                    !em.HasComponent<PrefabRef>(selected) ||
                    em.GetComponentData<PrefabRef>(selected).m_Prefab != model)
                {
                    owner = Entity.Null;
                    return;
                }
                double now = UnityEngine.Time.realtimeSinceStartupAsDouble;
                if (owner == selected && now < next && em.HasBuffer<B.LocationVisitor>(selected) &&
                    em.GetBuffer<B.LocationVisitor>(selected, true).Length == count.Registered) return;
                var garden = GardenStats.Read(em, selected, selectedCastle.CountsAtHeight);
                garden.ReadLocalWalkers(em);
                count = garden.CountVisitors(em, selected);
                owner = selected;
                next = now + .25d;
            }
            catch (Exception ex)
            {
                failed = true;
                owner = Entity.Null;
                Mod.Log.Warn("Zusätzliche Gartenzählung für diese Sitzung ausgesetzt. " + ex.Message);
            }
        }

        public void Write(IJsonWriter writer)
        {
            if (owner == Entity.Null || owner != info.selectedEntity || info.selectedPrefab != model || count.Extra == 0)
            {
                original.Write(writer);
                return;
            }
            original.Write(new CountWriter(writer, count));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            owner = Entity.Null;
            int index = sections.IndexOf(this);
            if (index < 0) return;
            sections[index] = original;
            if (info.World?.IsCreated == true) info.RequestUpdate();
        }

        // Nur den einzelnen Zahlenwert beim Schreiben der ausgewählten Schlossansicht ergänzen.
        private sealed class CountWriter : IJsonWriter
        {
            private readonly IJsonWriter output;
            private readonly VisitorTotal value;
            private bool visitors;

            public CountWriter(IJsonWriter writer, VisitorTotal total)
            {
                output = writer;
                value = total;
            }

            public void PropertyName(string name)
            {
                visitors = name == "currentVisitors";
                output.PropertyName(name);
            }

            public void Write(int number)
            {
                bool match = visitors && number == value.Registered;
                output.Write(match ? value.Total : number);
                visitors = false;
            }

            public string debugName => output.debugName;
            public void TypeBegin(string name) => output.TypeBegin(name);
            public void TypeEnd() => output.TypeEnd();
            public void MapBegin(uint size) => output.MapBegin(size);
            public void MapEnd() => output.MapEnd();
            public void ArrayBegin(uint size) => output.ArrayBegin(size);
            public void ArrayEnd() => output.ArrayEnd();
            public void WriteNull() => output.WriteNull();
            public void Write(bool v) => output.Write(v);
            public void Write(uint v) => output.Write(v);
            public void Write(long v) => output.Write(v);
            public void Write(ulong v) => output.Write(v);
            public void Write(float v) => output.Write(v);
            public void Write(double v) => output.Write(v);
            public void Write(string v) => output.Write(v);
        }
    }
}
