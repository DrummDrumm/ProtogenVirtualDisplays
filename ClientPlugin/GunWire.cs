using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using VRage.FileSystem;
using VRage.Game.Entity;
using VRageMath;
using Pen = ProtogenVirtualDisplays.DriveStatus.Pen;

namespace ProtogenVirtualDisplays;

/// <summary>
/// A gun's own wireframe for the weapons display: the block's 3D model and its moving parts (a turret's base and
/// barrels), each where it is now, so a turret is drawn the way it is aiming. The models are read from the game's or
/// the mod's .mwm files on a background thread, once each; until a model is read, or when it can't be, the caller draws
/// its own figure. Read only, on this PC.
/// </summary>
internal static class GunWire
{
    /// <summary>A gun's parts at one moment: each model file with where it sits in the block's own space.</summary>
    internal sealed class Pose
    {
        public readonly List<(string Path, Matrix M)> Parts = new List<(string, Matrix)>();
        /// <summary>The simplified model's edges in the block's space, made once every model is read.</summary>
        public Model Model;
        public bool Failed;
    }

    /// <summary>One line of the simplified model, with the faces either side of it (N2 zero at an open edge; both zero
    /// for a part too thin to have faces, such as a rod).</summary>
    internal struct Edge
    {
        public Vector3 A, B, N1, N2;
    }

    /// <summary>The simplified model: its lines, its surface (to hide what's behind), and the lines as last seen.</summary>
    internal sealed class Model
    {
        public Edge[] Edges;
        public Vector3[] Tris;
        public float Cell;
        public Vector3 Centre;
        public float Radius;
        public double SeenAt = -100;
        public readonly List<(float X1, float Y1, float X2, float Y2, bool Outline)> Seen = new List<(float, float, float, float, bool)>();
    }

    /// <summary>The detail kept: the model's longest side in this many cells.</summary>
    private const float Cells = 18;
    /// <summary>Faces meeting at less than about 55 degrees are one surface: no line between them.</summary>
    private const float Crease = 0.57f;
    /// <summary>The hidden-line picture's size (points across), and how often the view is worked out afresh (seconds).</summary>
    private const int Res = 128;
    private const double Refresh = 0.15;

    /// <summary>A model file's simplified surface and lines, in the file's own space.</summary>
    private sealed class Piece
    {
        public Edge[] Edges;
        public Vector3[] Tris;
    }

    // each file is simplified once per level of detail; each pose's figure is put together once
    private static readonly Dictionary<(MwmMesh, int), Piece> pieces = new Dictionary<(MwmMesh, int), Piece>();
    private static readonly Dictionary<MwmMesh, (Vector3 Lo, Vector3 Hi)> bounds = new Dictionary<MwmMesh, (Vector3, Vector3)>();
    private static readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
    private static readonly Dictionary<string, MwmMesh> meshes = new Dictionary<string, MwmMesh>(StringComparer.OrdinalIgnoreCase);
    // where each mod's model is; game thread only
    private static readonly Dictionary<(string Mod, string Model), string> paths = new Dictionary<(string, string), string>();
    private static readonly HashSet<string> loading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The gun's parts as they are now. Call on the game's thread (it reads the entity's moving parts).</summary>
    public static Pose Snap(MyCubeBlock b)
    {
        var p = new Pose();
        try { Walk(b, Matrix.Identity, b.BlockDefinition, p, 0); }
        catch (Exception e) { Plugin.Log.Throttled("weapons: a gun's model can't be read: " + e.Message); p.Failed = true; }
        if (p.Parts.Count == 0) p.Failed = true;
        return p;
    }

    private static void Walk(MyEntity e, Matrix rel, MyCubeBlockDefinition def, Pose p, int depth)
    {
        string path = Resolve(e.Model?.AssetName, def);
        if (path != null) p.Parts.Add((path, rel));
        if (depth > 5 || e.Subparts == null) return;
        foreach (var sp in e.Subparts.Values)
        {
            if (sp == null || sp.Closed || sp.PositionComp == null) continue;
            // a moving part's matrix is relative to the part it hangs on
            Walk(sp, sp.PositionComp.LocalMatrixRef * rel, def, p, depth + 1);
        }
    }

    private static string Resolve(string model, MyCubeBlockDefinition def)
    {
        if (string.IsNullOrEmpty(model)) return null;
        if (Rooted(model)) return model;
        var mod = def?.Context?.ModPath;
        if (string.IsNullOrEmpty(mod)) return Path.Combine(MyFileSystem.ContentPath, model);
        // looked up once: on Linux that can mean reading folders
        if (!paths.TryGetValue((mod, model), out var path))
            paths[(mod, model)] = path = Path.Combine(MwmMesh.Exists(Path.Combine(mod, model)) ? mod : MyFileSystem.ContentPath, model);
        return path;
    }

    /// <summary>A full path, a Windows one (C:\...) on any system: native Linux doesn't count those as full by itself.</summary>
    internal static bool Rooted(string path) =>
        Path.IsPathRooted(path) || path.Length > 2 && path[1] == ':' && (path[2] == '\\' || path[2] == '/');

    /// <summary>A model once it's read: null while it loads (it starts loading in the background) or if it can't be read.</summary>
    private static MwmMesh Mesh(string path, out bool done)
    {
        lock (meshes)
        {
            if (meshes.TryGetValue(path, out var m)) { done = true; return m; }
            done = false;
            if (loading.Add(path))
                Task.Run(() =>
                {
                    MwmMesh r = null;
                    try { r = MwmMesh.Load(path); } catch { }
                    lock (meshes) { meshes[path] = r; loading.Remove(path); }
                });
            return null;
        }
    }

    /// <summary>The pose's simplified model, once all its files are read; null while they load or if none can be.</summary>
    private static Model Ready(Pose p)
    {
        if (p.Model != null || p.Failed) return p.Model;
        var parts = new List<(MwmMesh Mesh, Matrix M)>();
        foreach (var (path, m) in p.Parts)
        {
            var mesh = Mesh(path, out bool done);
            if (!done) return null;
            if (mesh != null && mesh.Tri.Length > 0) parts.Add((mesh, m));
        }
        var key = new System.Text.StringBuilder();
        foreach (var (path, m) in p.Parts)
        {
            key.Append(path);
            // to about 3 degrees and 5 cm: smaller moves don't show
            foreach (float f in new[] { m.M11, m.M12, m.M13, m.M21, m.M22, m.M23, m.M31, m.M32, m.M33, m.M41, m.M42, m.M43 })
                key.Append(',').Append((int)Math.Round(f * 20));
        }
        if (!models.TryGetValue(key.ToString(), out var model))
        {
            if (models.Count > 32) models.Clear();
            models[key.ToString()] = model = Simplify(parts);
        }
        if (model.Edges.Length == 0) { p.Failed = true; return null; }
        p.Model = model;
        return model;
    }

    /// <summary>
    /// A coarse copy of the parts' surfaces, so the figure is a few long lines instead of every rivet: corners in the same
    /// cell of a grid become one, scraps smaller than a few cells are dropped, and each line keeps its faces' directions so
    /// the drawing can pick out the outline.
    /// </summary>
    internal static Model Simplify(List<(MwmMesh Mesh, Matrix M)> parts)
    {
        var lo = new Vector3(float.MaxValue);
        var hi = new Vector3(float.MinValue);
        foreach (var (mesh, m) in parts)
        {
            if (!bounds.TryGetValue(mesh, out var box))
            {
                box = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
                for (int i = 0; i + 2 < mesh.Pos.Length; i += 3)
                {
                    var q = new Vector3(mesh.Pos[i], mesh.Pos[i + 1], mesh.Pos[i + 2]);
                    box = (Vector3.Min(box.Lo, q), Vector3.Max(box.Hi, q));
                }
                bounds[mesh] = box;
            }
            for (int i = 0; i < 8; i++)
            {
                var q = Vector3.Transform(new Vector3((i & 1) == 0 ? box.Lo.X : box.Hi.X, (i & 2) == 0 ? box.Lo.Y : box.Hi.Y, (i & 4) == 0 ? box.Lo.Z : box.Hi.Z), m);
                lo = Vector3.Min(lo, q);
                hi = Vector3.Max(hi, q);
            }
        }
        var size = hi - lo;
        float longest = Math.Max(size.X, Math.Max(size.Y, size.Z));
        var result = new List<Edge>();
        var surface = new List<Vector3>();
        if (!(longest > 1e-3f)) return new Model { Edges = new Edge[0], Tris = new Vector3[0] };
        // steps of about 9%, so a gun's cell doesn't change as it aims
        int level = (int)Math.Round(Math.Log(longest / Cells) * 8);
        float cell = (float)Math.Exp(level / 8.0);

        // part by part, so a turret's moving pieces stay apart
        foreach (var (mesh, m) in parts)
        {
            if (!pieces.TryGetValue((mesh, level), out var piece)) pieces[(mesh, level)] = piece = Coarse(mesh, cell);
            foreach (var e in piece.Edges)
                result.Add(new Edge
                {
                    A = Vector3.Transform(e.A, m), B = Vector3.Transform(e.B, m),
                    N1 = Vector3.TransformNormal(e.N1, m), N2 = Vector3.TransformNormal(e.N2, m),
                });
            foreach (var q in piece.Tris) surface.Add(Vector3.Transform(q, m));
        }
        var model = new Model { Edges = result.ToArray(), Tris = surface.ToArray(), Cell = cell };
        // fit by the model's sphere so it doesn't grow and shrink as it turns
        var elo = new Vector3(float.MaxValue);
        var ehi = new Vector3(float.MinValue);
        foreach (var e in result)
        {
            elo = Vector3.Min(elo, Vector3.Min(e.A, e.B));
            ehi = Vector3.Max(ehi, Vector3.Max(e.A, e.B));
        }
        model.Centre = (elo + ehi) / 2;
        foreach (var e in result) model.Radius = Math.Max(model.Radius, Math.Max((e.A - model.Centre).Length(), (e.B - model.Centre).Length()));
        return model;
    }

    private static Piece Coarse(MwmMesh mesh, float cell)
    {
        var v = new Vector3[mesh.Pos.Length / 3];
        var lo = new Vector3(float.MaxValue);
        for (int i = 0; i < v.Length; i++)
        {
            v[i] = new Vector3(mesh.Pos[i * 3], mesh.Pos[i * 3 + 1], mesh.Pos[i * 3 + 2]);
            lo = Vector3.Min(lo, v[i]);
        }
        var t = mesh.Tri;
        var result = new List<Edge>();
        var surface = new List<Vector3>();
        var ids = new Dictionary<Vector3I, int>();
        var sum = new List<Vector3>();
        var count = new List<int>();
        var of = new int[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3I.Floor((v[i] - lo) / cell);
            if (!ids.TryGetValue(key, out int id)) { ids[key] = id = sum.Count; sum.Add(Vector3.Zero); count.Add(0); }
            sum[id] += v[i];
            count[id]++;
            of[i] = id;
        }
        var pt = new Vector3[sum.Count];
        for (int i = 0; i < pt.Length; i++) pt[i] = sum[i] / count[i];

        var root = new int[pt.Length];
        for (int i = 0; i < root.Length; i++) root[i] = i;
        int Find(int i) { while (root[i] != i) i = root[i] = root[root[i]]; return i; }
        void Join(int a, int b) { a = Find(a); b = Find(b); if (a != b) root[a] = b; }
        static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

        var faces = new Dictionary<(int, int), (Vector3 N1, Vector3 N2)>();
        var thin = new HashSet<(int, int)>();
        var seen = new HashSet<(int, int, int)>();
        // models differ in which way round their triangles go: the volume's sign says
        double volume = 0;
        for (int i = 0; i + 2 < t.Length; i += 3)
            volume += Vector3.Dot(v[t[i]] - lo, Vector3.Cross(v[t[i + 1]] - lo, v[t[i + 2]] - lo));
        float sign = volume < 0 ? -1 : 1;
        for (int i = 0; i + 2 < t.Length; i += 3)
        {
            int a = of[t[i]], b = of[t[i + 1]], c = of[t[i + 2]];
            if (a == b || b == c || a == c)
            {
                int y = a != b ? b : c;
                if (a != y) { thin.Add(Key(a, y)); Join(a, y); }
                continue;
            }
            var sorted = new[] { a, b, c };
            Array.Sort(sorted);
            if (!seen.Add((sorted[0], sorted[1], sorted[2]))) continue;
            var n = Vector3.Cross(pt[b] - pt[a], pt[c] - pt[a]);
            float len = n.Length();
            if (len < 1e-9f) continue;
            n *= sign / len;
            surface.Add(pt[a]);
            surface.Add(pt[b]);
            surface.Add(pt[c]);
            foreach (var k in new[] { Key(a, b), Key(b, c), Key(c, a) })
            {
                if (!faces.TryGetValue(k, out var f)) faces[k] = (n, Vector3.Zero);
                else if (f.N2 == Vector3.Zero) faces[k] = (f.N1, n);
            }
            Join(a, b);
            Join(b, c);
        }

        // the size of each joined piece: scraps go
        var min = new Dictionary<int, Vector3>();
        var max = new Dictionary<int, Vector3>();
        for (int i = 0; i < pt.Length; i++)
        {
            int r = Find(i);
            min[r] = min.TryGetValue(r, out var a) ? Vector3.Min(a, pt[i]) : pt[i];
            max[r] = max.TryGetValue(r, out var b) ? Vector3.Max(b, pt[i]) : pt[i];
        }
        bool Scrap(int i) { int r = Find(i); return (max[r] - min[r]).Length() < cell * 4; }

        foreach (var kv in faces)
            if (!Scrap(kv.Key.Item1))
                result.Add(new Edge { A = pt[kv.Key.Item1], B = pt[kv.Key.Item2], N1 = kv.Value.N1, N2 = kv.Value.N2 });
        // rods and blades thinner than a cell keep their longer strokes
        foreach (var k in thin)
            if (!faces.ContainsKey(k) && !Scrap(k.Item1) && (pt[k.Item1] - pt[k.Item2]).Length() > cell * 1.6f)
                result.Add(new Edge { A = pt[k.Item1], B = pt[k.Item2] });
        return new Piece { Edges = result.ToArray(), Tris = surface.ToArray() };
    }

    /// <summary>Draws the gun turning slowly, fitted into the box centred on (cx, cy). False while its model loads or if
    /// it can't be read, so the caller draws its own figure.</summary>
    public static bool Draw(Pen pen, Pose pose, float cx, float cy, float w, float h, Color c, double t)
    {
        var model = pose == null ? null : Ready(pose);
        if (model == null) return false;
        Draw(pen, model, cx, cy, w, h, c, t);
        return true;
    }

    /// <summary>The lines you can see: the outline bright and thick, the sharp folds thinner and fainter.</summary>
    internal static void Draw(Pen pen, Model model, float cx, float cy, float w, float h, Color c, double t)
    {
        if (model.Radius < 1e-4f) return;
        if (t - model.SeenAt >= Refresh || t < model.SeenAt) { model.SeenAt = t; Look(model, t); }
        float k = Math.Min(w, h) * 0.52f / model.Radius;
        var faint = new Color(c.R, c.G, c.B, (byte)150);
        // the folds first, so the outline lies over them
        for (int pass = 0; pass < 2; pass++)
            foreach (var l in model.Seen)
                if (l.Outline == (pass == 1))
                    pen.Line(cx + l.X1 * k, cy - l.Y1 * k, cx + l.X2 * k, cy - l.Y2 * k, l.Outline ? 2f : 1.1f, l.Outline ? c : faint);
    }

    /// <summary>Works out the lines seen from the view at time t: a small depth picture of the surface, then each line
    /// kept only where nothing is in front of it.</summary>
    internal static void Look(Model model, double t)
    {
        // a three-quarter view from a little above, turning about the block's up; the eye is toward +Z
        var view = Matrix.CreateRotationY((float)(t * 0.35)) * Matrix.CreateRotationX(0.38f);
        float scale = (Res - 4) * 0.5f / model.Radius;
        Vector3 At(Vector3 v)
        {
            var q = Vector3.Transform(v - model.Centre, view);
            return new Vector3(Res * 0.5f + q.X * scale, Res * 0.5f + q.Y * scale, q.Z * scale);
        }

        var depth = new float[Res * Res];
        for (int i = 0; i < depth.Length; i++) depth[i] = float.MinValue;
        for (int i = 0; i + 2 < model.Tris.Length; i += 3)
        {
            Vector3 a = At(model.Tris[i]), b = At(model.Tris[i + 1]), d = At(model.Tris[i + 2]);
            float area = (b.X - a.X) * (d.Y - a.Y) - (b.Y - a.Y) * (d.X - a.X);
            if (Math.Abs(area) < 1e-3f) continue;
            int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, d.X))), x1 = Math.Min(Res - 1, (int)Math.Max(a.X, Math.Max(b.X, d.X)) + 1);
            int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, d.Y))), y1 = Math.Min(Res - 1, (int)Math.Max(a.Y, Math.Max(b.Y, d.Y)) + 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.X - px) * (d.Y - py) - (b.Y - py) * (d.X - px)) / area;
                    float v = ((d.X - px) * (a.Y - py) - (d.Y - py) * (a.X - px)) / area;
                    if (u < 0 || v < 0 || u + v > 1) continue;
                    float z = u * a.Z + v * b.Z + (1 - u - v) * d.Z;
                    if (z > depth[y * Res + x]) depth[y * Res + x] = z;
                }
        }

        float slack = model.Cell * scale * 0.9f;
        // a point shows if any of the points round it is no nearer than it, so lines on an edge aren't broken
        bool Shows(Vector3 q)
        {
            int x = (int)q.X, y = (int)q.Y;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int ix = x + dx, iy = y + dy;
                    if (ix < 0 || iy < 0 || ix >= Res || iy >= Res || depth[iy * Res + ix] <= q.Z + slack) return true;
                }
            return false;
        }

        model.Seen.Clear();
        float back = 1 / scale;
        foreach (var e in model.Edges)
        {
            float z1 = Vector3.TransformNormal(e.N1, view).Z, z2 = Vector3.TransformNormal(e.N2, view).Z;
            bool rod = e.N1 == Vector3.Zero, open = !rod && e.N2 == Vector3.Zero;
            bool outline = rod || (open ? z1 > 0 : (z1 > 0) != (z2 > 0));
            bool fold = !outline && !open && z1 > 0 && z2 > 0 && Vector3.Dot(e.N1, e.N2) < Crease;
            if (!outline && !fold) continue;
            Vector3 a = At(e.A), b = At(e.B);
            float length = (float)Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
            // too short to read: leave it out
            if (length < (outline ? 2.5f : 5f)) continue;
            int steps = Math.Max(2, (int)(length / 2));
            int from = -1;
            for (int i = 0; i <= steps + 1; i++)
            {
                bool shows = i <= steps && Shows(Vector3.Lerp(a, b, i / (float)steps));
                if (shows) { if (from < 0) from = i; continue; }
                if (from >= 0 && i - 1 > from)
                {
                    Vector3 q = Vector3.Lerp(a, b, from / (float)steps), r = Vector3.Lerp(a, b, (i - 1) / (float)steps);
                    model.Seen.Add(((q.X - Res * 0.5f) * back, (q.Y - Res * 0.5f) * back, (r.X - Res * 0.5f) * back, (r.Y - Res * 0.5f) * back, outline));
                }
                from = -1;
            }
        }
    }

    public static void Clear()
    {
        paths.Clear();
        lock (meshes) meshes.Clear();
        pieces.Clear();
        bounds.Clear();
        models.Clear();
        MwmMesh.ClearCache();
    }
}
