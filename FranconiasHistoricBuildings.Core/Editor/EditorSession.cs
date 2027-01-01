using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using cohtml.Net;
using Colossal.Mathematics;
using Colossal.UI;
using Game;
using Game.Common;
using Game.Prefabs;
using Game.Rendering;
using Game.SceneFlow;
using Unity.Entities;
using Unity.Mathematics;
using Color = UnityEngine.Color;
using O = Game.Objects;

namespace FranconiasHistoricBuildings
{
    internal sealed class EditorSession : IDisposable
    {
        private static readonly Lazy<string> Ui = new(() =>
        {
            using var stream = typeof(EditorSession).Assembly.GetManifestResourceStream("FranconiasHistoricBuildings.Hofziele.js");
            using var reader = new System.IO.StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        });

        internal readonly BuildingPrefab Asset;
        internal readonly List<Entity> Locations = new();
        internal bool Visible { get; private set; } = true;
        private readonly CourtPlan plan;
        private readonly BenchTracker benches = new();
        private readonly Action notify;
        private readonly string target, call;
        private CourtLayout current;
        private View view;
        private Action unbind;
        private bool german, overlayFailed, uiFailed, closed;
        private string pending;
        private int selected;

        internal EditorSession(BuildingPrefab asset, CourtPlan plan, CourtLayout current, Action notify)
        {
            Asset = asset;
            this.plan = plan;
            this.current = current;
            this.notify = notify;
            target = "window.__" + plan.Name.ToLowerInvariant() + "Hof";
            call = "FranconiasHistoricBuildings.Core." + plan.Name + ".hofziele";
        }

        private string Command(string request)
        {
            if (closed || Asset == null || GameManager.instance.gameMode != GameMode.Editor ||
                GameManager.instance.isGameLoading) return "inactive";
            if (string.IsNullOrEmpty(request) || request.Length > 65032) return "invalid";
            if (request == "hide" || request == "show")
            {
                Visible = request == "show";
                return "ok";
            }
            if (request.StartsWith("pick:", StringComparison.Ordinal))
            {
                int.TryParse(request.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out selected);
                return "ok";
            }
            if (pending != null) return "busy";
            pending = request;
            return "queued";
        }

        private void Send(string js)
        {
            if (view != null && view.IsReadyForBindings()) view.ExecuteScript("if(" + target + ")" + target + "." + js + ";");
        }

        private void Scan()
        {
            if (benches.Scan(Asset)) Send("benches(" + BenchData() + "," + benches.Revision + ")");
        }

        private string Save(string request)
        {
            if (Asset == null || closed) return "inactive";
            Scan();
            string token = benches.Revision.ToString(CultureInfo.InvariantCulture) + "/";
            if (!request.StartsWith(token, StringComparison.Ordinal)) return "stale";
            var next = plan.Decode(request.Substring(token.Length));
            if (next == null || !benches.ContainsAll(next.Benches)) return "invalid";
            string result = CourtChanges.Apply(Asset, plan, current, next, CourtPlan.DataRoot, notify);
            if (result == "saved" || result == "applied") current = next;
            return result;
        }

        internal bool IsCurrent(PrefabSystem prefabs) =>
            !closed && Asset != null && Asset.asset != null && prefabs.TryGetEntity(Asset, out var key) &&
            !prefabs.EntityManager.HasComponent<Deleted>(key) && prefabs.TryGetPrefab<BuildingPrefab>(key, out var current) &&
            ReferenceEquals(current, Asset);

        // Änderungen am Gebäude laufen im ToolUpdate und nie im UI-Callback.
        internal void Flush(PrefabSystem prefabs)
        {
            if (pending == null) return;
            var request = pending;
            pending = null;
            string result;
            try { result = IsCurrent(prefabs) ? Save(request) : "stale"; }
            catch (Exception ex)
            {
                Mod.Log.Warn(plan.Name + " · Speichern fehlgeschlagen. " + ex);
                result = "error";
            }
            try { Send("result('" + result + "')"); }
            catch (Exception ex) { Mod.Log.Warn(plan.Name + " · Rückmeldung fehlgeschlagen. " + ex.Message); }
        }

        private string BenchData()
        {
            var args = new StringBuilder("[");
            foreach (var seat in benches.Seats)
            {
                if (args.Length != 1) args.Append(',');
                var k = seat.Key;
                args.Append(FormattableString.Invariant($"['{k.x}:{k.y}:{k.z}',"));
                Project(args, plan, seat.Point);
                args.Append(',').Append(seat.Id).Append(']');
            }
            return args.Append(']').ToString();
        }

        private static void Project(StringBuilder args, CourtPlan plan, float3 p)
        {
            float x = p.x * plan.Side, y = p.z - 2f;
            if (plan.Name == "Kaiserburg")
            {
                // Genordete Karte mit dem Himmelstor auf der rechten Seite.
                y = x;
                x = p.z;
            }
            else if (plan.Name == "Ehrenburg")
            {
                // Längsachse der Hofkarte von der Straße zum alten Schlosshof.
                y = -x;
                x = -p.z;
            }
            else if (plan.Name == "Callenberg")
            {
                // Die Gartenachse des Schlosses ist gegenüber dem Modell gedreht.
                x += .8f;
                float z = p.z + 8.435f;
                y = .35f + .6f * x - .8f * z;
                x = 3.2f - .8f * x - .6f * z;
            }
            args.Append(x.ToString("R", CultureInfo.InvariantCulture)).Append(',');
            args.Append(y.ToString("R", CultureInfo.InvariantCulture));
        }

        internal static string Script(CourtPlan plan, CourtLayout layout, bool german, bool visible, string banks, int revision)
        {
            var args = new StringBuilder("'").Append(plan.Name).Append("', [");
            for (int i = 0; i < plan.Links.Count; ++i)
            {
                if (i != 0) args.Append(',');
                var range = plan.Range(i);
                // Auch Durchgänge zeichnen. Der leere Bereich (0, 0) sperrt sie für Hofziele.
                var c = plan.Links[i].Curve;
                args.Append('[');
                Project(args, plan, c.a); args.Append(','); Project(args, plan, c.b); args.Append(',');
                Project(args, plan, c.c); args.Append(','); Project(args, plan, c.d);
                args.Append(',').Append(range.x).Append(',').Append(range.y).Append(']');
            }
            args.Append("], '").Append(layout.Raw).Append("', '").Append(plan.Standard).Append("', ")
                .Append(german ? "true" : "false").Append(", ").Append(plan.Fallback ? "true" : "false")
                .Append(", ").Append(visible ? "true" : "false").Append(", [");
            Project(args, plan, plan.Door);
            args.Append("], ").Append(banks).Append(", ").Append(revision)
                .Append(", '").Append(Mod.Version).Append("'");
            return Ui.Value.Replace("/*COURT_ARGUMENTS*/", args.ToString());
        }

        internal void Refresh(View next, bool de)
        {
            if (closed || Asset == null) return;
            try
            {
                RefreshView(next, de);
                uiFailed = false;
            }
            catch (Exception ex)
            {
                if (!uiFailed) Mod.Log.Warn(plan.Name + " · Oberfläche konnte nicht aktualisiert werden. " + ex.Message);
                uiFailed = true;
            }
        }

        private void RefreshView(View next, bool de)
        {
            if (next == null || !next.IsReadyForBindings()) return;
            if (view == next)
            {
                Scan();
                if (german != de) Send(de ? "locale(true)" : "locale(false)");
                german = de;
                return;
            }
            Detach();
            benches.Scan(Asset);
            german = de;
            var source = Script(plan, current, german, Visible, BenchData(), benches.Revision);
            var handle = next.BindCall(call, new Func<string, string>(Command));
            view = next;
            unbind = () => next.UnbindCall(handle);
            try { next.ExecuteScript(source); }
            catch { Detach(); throw; }
        }

        private void Detach()
        {
            var old = view;
            var release = unbind;
            unbind = null;
            view = null;
            pending = null;
            if (old == null) return;
            try
            {
                if (!ReferenceEquals(UIManager.defaultUISystem?.defaultUIView?.View, old)) return;
                try
                {
                    if (old.IsReadyForBindings()) old.ExecuteScript("if(" + target + ")" + target + ".dispose();");
                }
                finally { release?.Invoke(); }
            }
            catch (Exception ex) { Mod.Log.Warn("Hofeditor schließen. " + ex.Message); }
        }

        internal void Draw(EntityManager em, PrefabSystem prefabs, OverlayRenderSystem overlay)
        {
            if (overlayFailed || !Visible || closed || Locations.Count == 0 || Asset == null) return;
            try
            {
                if (!prefabs.TryGetEntity(Asset, out var key)) return;
                foreach (var e in Locations)
                {
                    if (!em.Exists(e) || em.HasComponent<Deleted>(e) || !em.HasComponent<O.Transform>(e) ||
                        !em.HasComponent<PrefabRef>(e) || em.GetComponentData<PrefabRef>(e).m_Prefab != key) continue;
                    Paint(overlay, em.GetComponentData<O.Transform>(e));
                }
            }
            catch (Exception ex)
            {
                overlayFailed = true;
                Mod.Log.Warn(plan.Name + " · 3D-Anzeige pausiert. " + ex.Message);
            }
        }

        private void Paint(OverlayRenderSystem overlay, O.Transform root)
        {
            float3 Local(float3 p) => root.m_Position + math.mul(root.m_Rotation, p + new float3(0, .35f, 0));
            var buffer = overlay.GetBuffer(out var fence);
            fence.Complete();
            var rim = new Color(.02f, .12f, .17f, .94f);
            var aqua = new Color(.05f, .85f, .95f, .95f);
            var gold = new Color(1f, .63f, .12f, 1f);
            var grey = new Color(.42f, .46f, .49f, 1f);
            var violet = new Color(.73f, .43f, 1f, 1f);
            float size = plan.Name == "Veste" ? 1.48f : .76f;
            for (int i = 0; i < plan.Links.Count; ++i)
            {
                if (plan.Range(i).y == 0) continue;
                var c = plan.Links[i].Curve;
                buffer.DrawCurve(aqua, new Bezier4x3(Local(c.a), Local(c.b), Local(c.c), Local(c.d)), .21f);
            }
            for (int i = 0; i < current.Goals.Count; i++)
            {
                var point = current.Goals[i].Point;
                bool lower = plan.Name == "Kaiserburg" ? point.z < -5f :
                    plan.Name == "Ehrenburg" ? point.z < -58f : point.y < (plan.Name == "Veste" ? 12f : 5f);
                buffer.DrawCircle(rim, current.Weights[i] == 0 ? grey : lower ? gold : aqua,
                    .12f, 0, new float2(0, 1), Local(point), size);
            }
            foreach (var seat in benches.Seats)
            {
                bool off = BenchWeights.Get(current.Benches, seat.Point) == 0;
                var centre = Local(seat.Point + new float3(0, .8f, 0));
                buffer.DrawCircle(rim, selected == seat.Id ? gold : off ? grey : violet, .12f, 0,
                    new float2(0, 1), centre, size + .28f);
            }
            buffer.DrawCircle(rim, current.Weights[current.Goals.Count] == 0 ? grey : new Color(.98f, .98f, 1f, 1f),
                .18f, 0, new float2(0, 1), Local(plan.Door), size + .5f);
        }

        public void Dispose()
        {
            closed = true;
            Detach();
            Locations.Clear();
        }
    }
}
