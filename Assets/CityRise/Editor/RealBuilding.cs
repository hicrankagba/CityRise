using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace CityRise.EditorTools
{
    /// <summary>
    /// Günlük hayattaki gibi binalar: pencereleri duvara gömülü daireler, balkonlar, cumbalar, kat silmeleri,
    /// kiremit çatılar, klima ve çanak antenler. Her bina malzeme başına tek parçalı bir ağa birleştirilir.
    /// Binanın önü yerel +Z'ye bakar, y = 0 zemindir, ölçüler metredir.
    /// </summary>
    public static partial class RealBuilding
    {
        public class Mats
        {
            public Material wall, accent, stone, roof, glass, glassDark, curtain, frame, iron, wood, concrete, metal, leaf, bloom, glow;
        }

        public enum Style { Cumba, Balkon, Klasik }

        // ------------------------------------------------------------ Ağ kurucu

        public class Kit
        {
            class Sub
            {
                public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
                public readonly List<Vector2> uv = new List<Vector2>();
                public readonly List<int> t = new List<int>();
            }

            readonly Dictionary<Material, Sub> subs = new Dictionary<Material, Sub>();
            readonly List<Material> order = new List<Material>();

            Sub For(Material m)
            {
                if (subs.TryGetValue(m, out var s)) return s;
                order.Add(m);
                return subs[m] = new Sub();
            }

            static Vector2 Metric(Vector3 p, Vector3 n)
            {
                float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
                return y >= x && y >= z ? new Vector2(p.x, p.z) : x >= z ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }

            /// <summary>Dışarıdan bakınca sol alt, sağ alt, sağ üst, sol üst. uv verilmezse metre cinsinden izdüşüm.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material m, Vector2[] uv = null)
            {
                var s = For(m);
                var n = Vector3.Cross(d - a, b - a);
                if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, b - a);
                n.Normalize();
                int i = s.v.Count;
                var ps = new[] { a, b, c, d };
                for (int k = 0; k < 4; k++) { s.v.Add(ps[k]); s.n.Add(n); s.uv.Add(uv != null ? uv[k] : Metric(ps[k], n)); }
                s.t.AddRange(new[] { i, i + 3, i + 2, i, i + 2, i + 1 });
            }

            public void Box(Vector3 c, Vector3 size, Material m) => Box(c, size, Quaternion.identity, m);

            public void Box(Vector3 c, Vector3 size, Quaternion q, Material m)
            {
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z) => c + q * new Vector3(x * h.x, y * h.y, z * h.z);
                Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), m);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), m);
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), m);
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), m);
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), m);
                Quad(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1), m);
            }

            /// <summary>İki nokta arasında yuvarlak boru ya da sütun.</summary>
            public void Pipe(Vector3 a, Vector3 b, float r0, float r1, Material m, int seg = 10)
            {
                var s = For(m);
                var dir = (b - a).normalized;
                var side = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var up = Vector3.Cross(side, dir);
                int start = s.v.Count;
                float len = Vector3.Distance(a, b);
                for (int i = 0; i <= seg; i++)
                {
                    float an = i * Mathf.PI * 2f / seg;
                    var d = side * Mathf.Cos(an) + up * Mathf.Sin(an);
                    s.v.Add(a + d * r0); s.n.Add(d); s.uv.Add(new Vector2(an * r0, 0));
                    s.v.Add(b + d * r1); s.n.Add(d); s.uv.Add(new Vector2(an * r0, len));
                }
                for (int i = 0; i < seg; i++)
                {
                    int k = start + i * 2;
                    // Sarım yönü normalle aynı tarafa baksın.
                    var face = Vector3.Cross(s.v[k + 1] - s.v[k], s.v[k + 2] - s.v[k]);
                    if (Vector3.Dot(face, s.n[k]) > 0) s.t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                    else s.t.AddRange(new[] { k, k + 2, k + 1, k + 2, k + 3, k + 1 });
                }
            }

            public void Ball(Vector3 c, float r, Material m, int seg = 7)
            {
                // Üst üste kesik koniler: küçük meyveler için yeterli.
                for (int i = 0; i < 4; i++)
                {
                    float a = Mathf.PI * i / 4f, b = Mathf.PI * (i + 1) / 4f;
                    Pipe(c - Vector3.up * Mathf.Cos(a) * r, c - Vector3.up * Mathf.Cos(b) * r, Mathf.Sin(a) * r, Mathf.Sin(b) * r, m, seg);
                }
            }

            /// <summary>Var olan bir ağı (kök uzayına çevirerek) ekler.</summary>
            public void Add(Mesh mesh, Matrix4x4 toRoot, Material m)
            {
                var s = For(m);
                int start = s.v.Count;
                var vs = mesh.vertices; var ns = mesh.normals; var us = mesh.uv;
                for (int i = 0; i < vs.Length; i++)
                {
                    s.v.Add(toRoot.MultiplyPoint3x4(vs[i]));
                    s.n.Add(toRoot.MultiplyVector(ns[i]).normalized);
                    s.uv.Add(us.Length > i ? us[i] : Vector2.zero);
                }
                foreach (int t in mesh.triangles) s.t.Add(start + t);
            }

            public Mesh ToMesh(string name, out Material[] mats)
            {
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
                var bases = new List<int>();
                foreach (var m in order) { bases.Add(v.Count); v.AddRange(subs[m].v); n.AddRange(subs[m].n); uv.AddRange(subs[m].uv); }
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
                mesh.subMeshCount = order.Count;
                for (int i = 0; i < order.Count; i++) mesh.SetTriangles(subs[order[i]].t, i, true, bases[i]);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                mats = order.ToArray();
                return mesh;
            }
        }

        /// <summary>Üretilen ağ kaydedilir (sahne dosyası şişmesin); TownBuilder sağlar.</summary>
        public static Func<Mesh, Mesh> SaveMesh = m => m;

        public static GameObject Emit(Kit k, string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = SaveMesh(k.ToMesh(name, out var mats));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        // ------------------------------------------------------------ Cephe

        struct Face
        {
            public Vector3 o, r, n;
            public Vector3 P(float x, float y, float d) => o + r * x + Vector3.up * y + n * d;
        }

        /// <summary>o: dışarıdan bakınca sol alt köşe, n: dışarı yönü.</summary>
        static Face F(Vector3 o, Vector3 n) => new Face { o = o, n = n, r = Vector3.Cross(Vector3.up, -n) };

        class Hole { public float x, y, w, h; public bool door, lit; }

        static void On(Kit k, Face f, float x, float y, float d, float w, float h, float depth, Material m)
        {
            var size = new Vector3(Mathf.Abs(f.r.x) * w + Mathf.Abs(f.n.x) * depth, h, Mathf.Abs(f.r.z) * w + Mathf.Abs(f.n.z) * depth);
            k.Box(f.P(x, y, d), size, m);
        }

        const float Reveal = 0.2f;

        /// <summary>Delikli duvar: pencere yerleri gerçekten boş, kenarları duvar kalınlığı kadar içeri döner.</summary>
        static void Wall(Kit k, Face f, float w, float h, List<Hole> holes, Material wall)
        {
            var xs = new SortedSet<float> { 0, w };
            var ys = new SortedSet<float> { 0, h };
            foreach (var o in holes) { xs.Add(o.x); xs.Add(o.x + o.w); ys.Add(o.y); ys.Add(o.y + o.h); }
            var X = new List<float>(xs); var Y = new List<float>(ys);
            for (int i = 0; i + 1 < X.Count; i++)
            for (int j = 0; j + 1 < Y.Count; j++)
            {
                float mx = (X[i] + X[i + 1]) * 0.5f, my = (Y[j] + Y[j + 1]) * 0.5f;
                if (holes.Exists(o => mx > o.x && mx < o.x + o.w && my > o.y && my < o.y + o.h)) continue;
                k.Quad(f.P(X[i], Y[j], 0), f.P(X[i + 1], Y[j], 0), f.P(X[i + 1], Y[j + 1], 0), f.P(X[i], Y[j + 1], 0), wall);
            }
            foreach (var o in holes)
            {
                float a = o.x, b = o.x + o.w, c = o.y, e = o.y + o.h;
                k.Quad(f.P(a, c, 0), f.P(a, c, -Reveal), f.P(a, e, -Reveal), f.P(a, e, 0), wall);
                k.Quad(f.P(b, c, -Reveal), f.P(b, c, 0), f.P(b, e, 0), f.P(b, e, -Reveal), wall);
                k.Quad(f.P(a, c, 0), f.P(b, c, 0), f.P(b, c, -Reveal), f.P(a, c, -Reveal), wall);
                k.Quad(f.P(a, e, -Reveal), f.P(b, e, -Reveal), f.P(b, e, 0), f.P(a, e, 0), wall);
            }
        }

        /// <summary>Pencere: doğrama, orta kayıt, cam, perde, mermer denizlik; istenirse söve ve panjur.</summary>
        static void Window(Kit k, Face f, Hole o, Mats m, Random rng, bool surround, bool shutters)
        {
            const float t = 0.07f;
            float cx = o.x + o.w * 0.5f, cy = o.y + o.h * 0.5f, d = -Reveal + 0.05f;
            var glass = rng.NextDouble() < 0.5 ? m.glass : m.glassDark;
            k.Quad(f.P(o.x, o.y, -Reveal + 0.02f), f.P(o.x + o.w, o.y, -Reveal + 0.02f), f.P(o.x + o.w, o.y + o.h, -Reveal + 0.02f), f.P(o.x, o.y + o.h, -Reveal + 0.02f), glass);
            On(k, f, o.x + t * 0.5f, cy, d, t, o.h, 0.08f, m.frame);
            On(k, f, o.x + o.w - t * 0.5f, cy, d, t, o.h, 0.08f, m.frame);
            On(k, f, cx, o.y + t * 0.5f, d, o.w, t, 0.08f, m.frame);
            On(k, f, cx, o.y + o.h - t * 0.5f, d, o.w, t, 0.08f, m.frame);
            if (o.w > 0.8f) On(k, f, cx, cy, d, t * 0.9f, o.h, 0.07f, m.frame);
            if (!o.door && o.h > 1.3f) On(k, f, cx, o.y + o.h * 0.72f, d, o.w, 0.05f, 0.07f, m.frame);
            if (o.door) On(k, f, cx, o.y + 0.4f, d, o.w, 0.1f, 0.07f, m.frame);
            // Perde: iki yanda toplanmış ya da yarıya inik stor.
            double roll = rng.NextDouble();
            float cd = -Reveal + 0.028f;
            void Cloth(float x0, float x1, float y0, float y1) =>
                k.Quad(f.P(x0, y0, cd), f.P(x1, y0, cd), f.P(x1, y1, cd), f.P(x0, y1, cd), m.curtain);
            if (roll < 0.45)
            {
                Cloth(o.x, o.x + o.w * 0.24f, o.y, o.y + o.h);
                Cloth(o.x + o.w * 0.76f, o.x + o.w, o.y, o.y + o.h);
            }
            else if (roll < 0.7) Cloth(o.x, o.x + o.w, o.y + o.h * (0.4f + 0.3f * (float)rng.NextDouble()), o.y + o.h);
            if (!o.door) On(k, f, cx, o.y - 0.03f, 0.0f, o.w + 0.16f, 0.06f, 0.2f, m.concrete);
            if (surround)
            {
                On(k, f, o.x - 0.07f, cy, 0.02f, 0.14f, o.h + 0.02f, 0.05f, m.accent);
                On(k, f, o.x + o.w + 0.07f, cy, 0.02f, 0.14f, o.h + 0.02f, 0.05f, m.accent);
                On(k, f, cx, o.y + o.h + 0.09f, 0.03f, o.w + 0.32f, 0.18f, 0.08f, m.accent);
                On(k, f, cx, o.y + o.h + 0.21f, 0.06f, o.w + 0.44f, 0.06f, 0.16f, m.accent);
            }
            if (shutters)
                foreach (float sx in new[] { o.x - 0.27f, o.x + o.w + 0.27f })
                {
                    On(k, f, sx, cy, 0.03f, 0.48f, o.h, 0.05f, m.wood);
                    for (float y = o.y + 0.12f; y < o.y + o.h - 0.08f; y += 0.13f) On(k, f, sx, y, 0.06f, 0.38f, 0.05f, 0.025f, m.wood);
                }
        }

        /// <summary>Demir korkuluk: üst ve alt lama, ince dikey çubuklar.</summary>
        static void Rail(Kit k, Vector3 a, Vector3 b, float h, Mats m)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.05f) return;
            var q = Quaternion.LookRotation(d / len);
            var mid = (a + b) * 0.5f;
            k.Box(mid + Vector3.up * h, new Vector3(0.06f, 0.05f, len), q, m.iron);
            k.Box(mid + Vector3.up * 0.1f, new Vector3(0.04f, 0.03f, len), q, m.iron);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 0.14f));
            for (int i = 0; i <= n; i++)
                k.Box(a + d * (i / (float)n) + Vector3.up * h * 0.5f, new Vector3(0.022f, h, 0.022f), q, m.iron);
        }

        static void Balcony(Kit k, Face f, float x0, float x1, float y, float depth, Mats m, bool solid)
        {
            On(k, f, (x0 + x1) * 0.5f, y - 0.09f, depth * 0.5f, x1 - x0, 0.18f, depth, m.concrete);
            On(k, f, (x0 + x1) * 0.5f, y - 0.02f, depth * 0.5f, x1 - x0 + 0.06f, 0.05f, depth + 0.06f, m.concrete);
            if (solid)
            {
                // Yarım duvar ve üstünde küpeşte.
                On(k, f, (x0 + x1) * 0.5f, y + 0.42f, depth - 0.06f, x1 - x0, 0.84f, 0.12f, m.wall);
                On(k, f, x0 + 0.06f, y + 0.42f, depth * 0.5f, 0.12f, 0.84f, depth, m.wall);
                On(k, f, x1 - 0.06f, y + 0.42f, depth * 0.5f, 0.12f, 0.84f, depth, m.wall);
                On(k, f, (x0 + x1) * 0.5f, y + 1.02f, depth - 0.06f, x1 - x0, 0.05f, 0.06f, m.metal);
                On(k, f, (x0 + x1) * 0.5f, y + 0.86f, depth - 0.06f, x1 - x0 + 0.04f, 0.05f, 0.18f, m.stone);
            }
            else
            {
                Rail(k, f.P(x0 + 0.05f, y, 0), f.P(x0 + 0.05f, y, depth - 0.05f), 1f, m);
                Rail(k, f.P(x1 - 0.05f, y, 0), f.P(x1 - 0.05f, y, depth - 0.05f), 1f, m);
                Rail(k, f.P(x0 + 0.05f, y, depth - 0.05f), f.P(x1 - 0.05f, y, depth - 0.05f), 1f, m);
            }
        }

        /// <summary>Çiçeklik: demir askılı ahşap kasa, içinden taşan yeşillik ve sardunyalar.</summary>
        static void FlowerBox(Kit k, Face f, float cx, float y, float d, float w, Mats m, Random rng)
        {
            On(k, f, cx, y, d + 0.13f, w, 0.2f, 0.24f, m.wood);
            for (float x = -w * 0.5f + 0.08f; x < w * 0.5f; x += 0.13f)
            {
                float j = (float)rng.NextDouble();
                k.Ball(f.P(cx + x, y + 0.13f + j * 0.05f, d + 0.1f + j * 0.08f), 0.1f + j * 0.03f, m.leaf, 5);
                if (j > 0.3f) k.Ball(f.P(cx + x, y + 0.25f, d + 0.16f + j * 0.06f), 0.055f, m.bloom, 5);
                if (j < 0.55f) k.Ball(f.P(cx + x, y + 0.02f, d + 0.27f), 0.07f, j < 0.25f ? m.bloom : m.leaf, 5);
            }
        }

        /// <summary>Duvar feneri: demir kol ve camlı fener.</summary>
        static void WallLantern(Kit k, Vector3 at, Vector3 n, Mats m)
        {
            k.Pipe(at, at + n * 0.38f, 0.02f, 0.02f, m.iron, 6);
            Lantern(k, at + n * 0.38f - Vector3.up * 0.42f, 0.75f, m);
        }

        static void Lantern(Kit k, Vector3 foot, float s, Mats m)
        {
            k.Pipe(foot, foot + Vector3.up * 0.06f * s, 0.08f * s, 0.12f * s, m.iron, 6);
            k.Pipe(foot + Vector3.up * 0.06f * s, foot + Vector3.up * 0.42f * s, 0.11f * s, 0.17f * s, m.glow, 6);
            k.Pipe(foot + Vector3.up * 0.42f * s, foot + Vector3.up * 0.58f * s, 0.23f * s, 0.04f * s, m.iron, 6);
            k.Ball(foot + Vector3.up * 0.61f * s, 0.045f * s, m.iron, 6);
        }

        /// <summary>Dökme demir sokak lambası: profilli gövde, kıvrık kollar ve fenerler. Kol -Z yönündedir; two: iki yana.</summary>
        public static GameObject StreetLamp(bool two, Mats m)
        {
            var k = new Kit();
            void Col(float y0, float y1, float r0, float r1) => k.Pipe(Vector3.up * y0, Vector3.up * y1, r0, r1, m.iron, 12);
            Col(0f, 0.12f, 0.24f, 0.24f); Col(0.12f, 0.2f, 0.24f, 0.15f); Col(0.2f, 0.85f, 0.14f, 0.12f);
            Col(0.85f, 0.95f, 0.16f, 0.16f); Col(0.95f, 1.05f, 0.16f, 0.07f); Col(1.05f, 4.3f, 0.07f, 0.05f);
            Col(3.3f, 3.4f, 0.09f, 0.09f); Col(4.3f, 4.42f, 0.08f, 0.02f);
            k.Ball(Vector3.up * 4.48f, 0.08f, m.iron, 8);
            foreach (float s in two ? new[] { -1f, 1f } : new[] { -1f })
            {
                var prev = new Vector3(0, 3.55f, 0);
                for (int i = 1; i <= 8; i++)
                {
                    float t = i / 8f;
                    var p = new Vector3(0, 3.55f + Mathf.Sin(t * Mathf.PI * 0.62f) * 0.72f, s * t * 1.0f);
                    k.Pipe(prev, p, 0.035f, 0.03f, m.iron, 6);
                    prev = p;
                }
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.6f, b = a + 0.6f, ra = 0.2f - i * 0.018f, rb = ra - 0.018f;
                    k.Pipe(new Vector3(0, 3.78f + Mathf.Sin(a) * ra, s * (0.36f + Mathf.Cos(a) * ra)), new Vector3(0, 3.78f + Mathf.Sin(b) * rb, s * (0.36f + Mathf.Cos(b) * rb)), 0.016f, 0.016f, m.iron, 5);
                }
                Lantern(k, prev - Vector3.up * 0.76f, 1.25f, m);
            }
            return Emit(k, "SokakLambasi", null);
        }

        /// <summary>Kafe masası: bezli şemsiye, yuvarlak masa ve iki bistro sandalyesi.</summary>
        public static GameObject CafeSet(Material cloth, Mats m)
        {
            var k = new Kit();
            k.Pipe(Vector3.zero, Vector3.up * 2.75f, 0.03f, 0.03f, m.wood, 8);
            k.Pipe(Vector3.zero, Vector3.up * 0.08f, 0.3f, 0.26f, m.iron, 14);
            k.Pipe(Vector3.up * 2.2f, Vector3.up * 2.72f, 1.55f, 0.04f, cloth, 8);
            k.Pipe(Vector3.up * 2.71f, Vector3.up * 2.19f, 0.04f, 1.54f, cloth, 8);
            k.Pipe(Vector3.up * 2.02f, Vector3.up * 2.2f, 1.56f, 1.55f, cloth, 8);
            k.Pipe(Vector3.up * 2.2f, Vector3.up * 2.02f, 1.54f, 1.55f, cloth, 8);
            k.Pipe(Vector3.up * 0.72f, Vector3.up * 0.76f, 0.45f, 0.45f, m.wood, 20);
            k.Pipe(Vector3.up * 0.76f, Vector3.up * 0.762f, 0.45f, 0f, m.wood, 20);
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(s * 0.85f, 0, 0.1f * s);
                k.Box(c + Vector3.up * 0.45f, new Vector3(0.42f, 0.04f, 0.42f), m.wood);
                foreach (float x in new[] { -0.18f, 0.18f }) foreach (float z in new[] { -0.18f, 0.18f })
                    k.Pipe(c + new Vector3(x, 0, z), c + new Vector3(x, 0.45f, z), 0.015f, 0.015f, m.iron, 5);
                foreach (float z in new[] { -0.18f, 0.18f }) k.Pipe(c + new Vector3(s * 0.19f, 0.45f, z), c + new Vector3(s * 0.25f, 0.9f, z), 0.015f, 0.015f, m.iron, 5);
                foreach (float y in new[] { 0.62f, 0.75f, 0.88f }) k.Box(c + new Vector3(s * (0.19f + (y - 0.45f) * 0.13f), y, 0), new Vector3(0.025f, 0.08f, 0.42f), m.wood);
            }
            return Emit(k, "KafeMasasi", null);
        }

        static void AirCon(Kit k, Face f, float x, float y, Mats m)
        {
            On(k, f, x, y, 0.22f, 0.85f, 0.6f, 0.34f, m.metal);
            k.Pipe(f.P(x - 0.12f, y, 0.392f), f.P(x - 0.12f, y, 0.4f), 0.23f, 0.23f, m.iron, 14);
            On(k, f, x, y - 0.33f, 0.18f, 0.7f, 0.04f, 0.36f, m.iron);
        }

        static void Dish(Kit k, Vector3 at, Mats m)
        {
            k.Pipe(at, at + Vector3.up * 0.7f, 0.025f, 0.025f, m.iron, 6);
            var c = at + Vector3.up * 0.75f;
            var dir = new Vector3(0.35f, 0.45f, 0.8f).normalized;
            k.Pipe(c, c + dir * 0.12f, 0.05f, 0.4f, m.metal, 16);
            k.Pipe(c + dir * 0.12f, c, 0.4f, 0.05f, m.metal, 16);
            k.Pipe(c, c + dir * 0.45f, 0.012f, 0.012f, m.iron, 5);
        }

        // ------------------------------------------------------------ Çatılar

        /// <summary>Saçaklı kırma (gable = false) ya da beşik çatı. Kiremit dokusu eğim boyunca yürür.</summary>
        static void TileRoof(Kit k, float x0, float x1, float z0, float z1, float y, float pitch, float eave, bool gable, Mats m, Material gableWall)
        {
            float ax = x0 - eave, bx = x1 + eave, az = z0 - eave, bz = z1 + eave;
            // Saçak altı ve oluk.
            k.Box(new Vector3((ax + bx) * 0.5f, y - 0.05f, (az + bz) * 0.5f), new Vector3(bx - ax, 0.1f, bz - az), m.accent);
            foreach (float z in new[] { az - 0.05f, bz + 0.05f }) k.Pipe(new Vector3(ax, y + 0.0f, z), new Vector3(bx, y + 0.0f, z), 0.07f, 0.07f, m.iron, 8);
            if (!gable) foreach (float x in new[] { ax - 0.05f, bx + 0.05f }) k.Pipe(new Vector3(x, y, az), new Vector3(x, y, bz), 0.07f, 0.07f, m.iron, 8);

            bool alongX = bx - ax >= bz - az;
            float half = (alongX ? bz - az : bx - ax) * 0.5f, rise = half * pitch;
            float inset = gable ? 0f : half;
            Vector3 r0 = alongX ? new Vector3(ax + inset, y + rise, (az + bz) * 0.5f) : new Vector3((ax + bx) * 0.5f, y + rise, az + inset);
            Vector3 r1 = alongX ? new Vector3(bx - inset, y + rise, (az + bz) * 0.5f) : new Vector3((ax + bx) * 0.5f, y + rise, bz - inset);
            Vector3 A = new Vector3(ax, y, az), B = new Vector3(bx, y, az), C = new Vector3(bx, y, bz), D = new Vector3(ax, y, bz);
            void Slope(Vector3 l, Vector3 r, Vector3 tr, Vector3 tl)
            {
                var along = (r - l).normalized;
                Vector2 U(Vector3 p) { float u = Vector3.Dot(p - l, along); return new Vector2(u, Vector3.Distance(p, l + along * u)); }
                k.Quad(l, r, tr, tl, m.roof, new[] { U(l), U(r), U(tr), U(tl) });
            }
            if (alongX) { Slope(C, D, r0, r1); Slope(A, B, r1, r0); }
            else { Slope(B, C, r1, r0); Slope(D, A, r0, r1); }
            if (!gable)
            {
                if (alongX) { Slope(B, C, r1, r1); Slope(D, A, r0, r0); }
                else { Slope(A, B, r0, r0); Slope(C, D, r1, r1); }
                Vector3 e0 = r0, e1 = r1;
                foreach (var (p, q) in alongX ? new[] { (A, e0), (D, e0), (B, e1), (C, e1) } : new[] { (A, e0), (B, e0), (D, e1), (C, e1) })
                    k.Pipe(p + Vector3.up * 0.03f, q + Vector3.up * 0.03f, 0.1f, 0.1f, m.roof, 8);
            }
            else
            {
                // Kalkan duvarları (saçaktan içeride) ve kenar tahtaları.
                foreach (float s in new[] { -1f, 1f })
                {
                    float hw = half - eave, top = hw * pitch;
                    if (alongX)
                    {
                        float x = s < 0 ? x0 : x1, zc = (az + bz) * 0.5f;
                        Vector3 p = new Vector3(x, y, zc - hw * s), q = new Vector3(x, y, zc + hw * s), t = new Vector3(x, y + top + eave * pitch - 0.05f, zc);
                        var e = Vector3.up * eave * pitch;
                        k.Quad(p, q, q + e, p + e, gableWall);
                        k.Quad(p + e, q + e, t, t, gableWall);
                    }
                    else
                    {
                        float z = s < 0 ? z0 : z1, xc = (ax + bx) * 0.5f;
                        Vector3 p = new Vector3(xc + hw * s, y, z), q = new Vector3(xc - hw * s, y, z), t = new Vector3(xc, y + top + eave * pitch - 0.05f, z);
                        var e = Vector3.up * eave * pitch;
                        k.Quad(p, q, q + e, p + e, gableWall);
                        k.Quad(p + e, q + e, t, t, gableWall);
                    }
                    var end = s < 0 ? r0 : r1;
                    var c1 = alongX ? (s < 0 ? A : B) : (s < 0 ? A : D);
                    var c2 = alongX ? (s < 0 ? D : C) : (s < 0 ? B : C);
                    foreach (var c in new[] { c1, c2 })
                    {
                        var d = end - c;
                        k.Box((end + c) * 0.5f - Vector3.up * 0.07f, new Vector3(0.05f, 0.2f, d.magnitude), Quaternion.LookRotation(d), m.accent);
                    }
                }
                // Saçağın alttan görünen yüzü.
                if (alongX) { k.Quad(D, C, r1, r0, m.wood); k.Quad(B, A, r0, r1, m.wood); }
                else { k.Quad(C, B, r0, r1, m.wood); k.Quad(A, D, r1, r0, m.wood); }
            }
            k.Pipe(r0 + Vector3.up * 0.03f, r1 + Vector3.up * 0.03f, 0.12f, 0.12f, m.roof, 8);
        }

        static void Chimney(Kit k, Vector3 at, float h, Mats m, Material body)
        {
            k.Box(at + Vector3.up * h * 0.5f, new Vector3(0.7f, h, 0.55f), body);
            k.Box(at + Vector3.up * (h + 0.05f), new Vector3(0.86f, 0.1f, 0.7f), m.concrete);
            foreach (float x in new[] { -0.17f, 0.17f }) k.Pipe(at + new Vector3(x, h + 0.1f, 0), at + new Vector3(x, h + 0.42f, 0), 0.1f, 0.09f, m.roof, 10);
        }

        /// <summary>Düz çatı: parapet, merdiven kulesi, güneş enerjisi ve su deposu, çanak antenler.</summary>
        static void FlatRoof(Kit k, float x0, float x1, float z0, float z1, float y, Mats m)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, w = x1 - x0, d = z1 - z0;
            k.Box(new Vector3(cx, y + 0.02f, cz), new Vector3(w, 0.06f, d), m.concrete);
            const float t = 0.2f, h = 0.9f;
            k.Box(new Vector3(cx, y + h * 0.5f, z0 + t * 0.5f), new Vector3(w, h, t), m.wall);
            k.Box(new Vector3(cx, y + h * 0.5f, z1 - t * 0.5f), new Vector3(w, h, t), m.wall);
            k.Box(new Vector3(x0 + t * 0.5f, y + h * 0.5f, cz), new Vector3(t, h, d), m.wall);
            k.Box(new Vector3(x1 - t * 0.5f, y + h * 0.5f, cz), new Vector3(t, h, d), m.wall);
            k.Box(new Vector3(cx, y + h, z0 + t * 0.5f), new Vector3(w + 0.1f, 0.07f, t + 0.12f), m.stone);
            k.Box(new Vector3(cx, y + h, z1 - t * 0.5f), new Vector3(w + 0.1f, 0.07f, t + 0.12f), m.stone);
            k.Box(new Vector3(x0 + t * 0.5f, y + h, cz), new Vector3(t + 0.12f, 0.07f, d + 0.1f), m.stone);
            k.Box(new Vector3(x1 - t * 0.5f, y + h, cz), new Vector3(t + 0.12f, 0.07f, d + 0.1f), m.stone);
            // Merdiven kulesi.
            var hut = new Vector3(x0 + 1.6f, y + 1.15f, z0 + 1.6f);
            k.Box(hut, new Vector3(2.2f, 2.3f, 2.2f), m.wall);
            k.Box(hut + Vector3.up * 1.2f, new Vector3(2.5f, 0.14f, 2.5f), m.concrete);
            k.Box(hut + new Vector3(0.3f, -0.15f, 1.12f), new Vector3(0.85f, 1.95f, 0.05f), m.iron);
            // Güneş enerjisi: eğik paneller ve üstünde yatay depo.
            var sol = new Vector3(x1 - 1.6f, y + 0.75f, cz);
            foreach (float x in new[] { -0.55f, 0.55f }) k.Box(sol + new Vector3(x, 0, 0.2f), new Vector3(1f, 0.08f, 1.8f), Quaternion.Euler(35f, 0, 0), m.glassDark);
            k.Pipe(sol + new Vector3(-0.9f, 0.75f, -0.75f), sol + new Vector3(0.9f, 0.75f, -0.75f), 0.28f, 0.28f, m.metal, 14);
            foreach (float x in new[] { -0.8f, 0.8f }) k.Box(sol + new Vector3(x, -0.05f, -0.75f), new Vector3(0.05f, 1.4f, 0.05f), m.iron);
            Dish(k, new Vector3(cx, y + h, z0 + 0.1f), m);
            Dish(k, new Vector3(cx + 0.9f, y + h, z0 + 0.1f), m);
        }

        // ------------------------------------------------------------ Apartman katları

        /// <summary>
        /// Dükkanın üstündeki daireler ve çatı. y0: ilk dairenin zemini. Döner: çatı tepesi.
        /// </summary>
        public static void Apartments(Transform parent, float W, float D, float y0, int floors, Style style, bool tiles, int seed, Mats m)
        {
            var k = new Kit();
            var rng = new Random(seed);
            const float fh = 2.95f;
            float hw = W * 0.5f, hd = D * 0.5f, H = floors * fh, top = y0 + H;

            // Ön cephe düzlemi: cumbalı binada orta kısım sokağa taşar.
            float jut = style == Style.Cumba ? 0.75f : 0f, bw = W * 0.58f;
            var front = F(new Vector3(hw, y0, hd), Vector3.forward);
            var holes = new List<Hole>();
            for (int i = 0; i < floors; i++)
            {
                float y = i * fh;
                if (style == Style.Cumba)
                {
                    float side = (W - bw) * 0.5f;
                    if (side > 1.2f) foreach (float x in new[] { side * 0.5f, W - side * 0.5f }) holes.Add(new Hole { x = x - 0.36f, y = y + 0.95f, w = 0.72f, h = 1.55f });
                }
                else if (style == Style.Balkon)
                {
                    holes.Add(new Hole { x = W * 0.5f - 1.9f, y = y + 0.12f, w = 1.7f, h = 2.2f, door = true });
                    holes.Add(new Hole { x = W * 0.5f + 0.2f, y = y + 0.95f, w = 1.6f, h = 1.37f });
                    if (W > 7f) holes.Add(new Hole { x = W - 1.55f, y = y + 0.95f, w = 1.0f, h = 1.37f });
                }
                else
                    foreach (float x in new[] { W * 0.19f, W * 0.5f, W * 0.81f })
                        holes.Add(new Hole { x = x - 0.5f, y = y + (x == W * 0.5f && i == 0 ? 0.12f : 0.85f), w = 1.0f, h = x == W * 0.5f && i == 0 ? 2.38f : 1.65f, door = x == W * 0.5f && i == 0 });
            }
            Wall(k, front, W, H, holes, m.wall);
            foreach (var o in holes) Window(k, front, o, m, rng, style != Style.Balkon, false);

            if (style == Style.Cumba)
            {
                // Cumba: ahşap payandalı çıkma; üç yüzü pencereli.
                float bx = bw * 0.5f;
                var bf = F(new Vector3(bx, y0 + 0.1f, hd + jut), Vector3.forward);
                var bh = new List<Hole>();
                for (int i = 0; i < floors; i++)
                    for (int w = 0; w < 3; w++)
                        bh.Add(new Hole { x = bw * (w + 0.5f) / 3f - 0.44f, y = i * fh + 0.8f, w = 0.88f, h = 1.65f });
                Wall(k, bf, bw, H - 0.1f, bh, m.accent);
                foreach (var o in bh) Window(k, bf, o, m, rng, false, false);
                foreach (var o in bh) if (o.x > bw * 0.33f && o.x < bw * 0.6f || floors == 1) FlowerBox(k, bf, o.x + o.w * 0.5f, o.y - 0.16f, 0f, 0.95f, m, rng);
                // Pencere altı ahşap panolar.
                foreach (var o in bh)
                {
                    float px = o.x + o.w * 0.5f, py = o.y - 0.42f;
                    foreach (float s in new[] { -1f, 1f }) { On(k, bf, px + s * 0.42f, py, 0.01f, 0.05f, 0.44f, 0.04f, m.wood); On(k, bf, px, py + s * 0.2f, 0.01f, 0.88f, 0.05f, 0.04f, m.wood); }
                }
                k.Quad(new Vector3(bx, y0 + 0.1f, hd), new Vector3(bx, y0 + 0.1f, hd + jut), new Vector3(bx, top, hd + jut), new Vector3(bx, top, hd), m.accent);
                k.Quad(new Vector3(-bx, y0 + 0.1f, hd + jut), new Vector3(-bx, y0 + 0.1f, hd), new Vector3(-bx, top, hd), new Vector3(-bx, top, hd + jut), m.accent);
                k.Box(new Vector3(0, y0 + 0.04f, hd + jut * 0.5f), new Vector3(bw + 0.12f, 0.16f, jut + 0.1f), m.wood);
                for (int i = 0; i <= 3; i++)
                {
                    float x = -bx + 0.12f + (bw - 0.24f) * i / 3f;
                    k.Box(new Vector3(x, y0 - 0.22f, hd + 0.3f), new Vector3(0.12f, 0.12f, 0.85f), Quaternion.Euler(-38f, 0, 0), m.wood);
                }
                // Ahşap köşe dikmeleri ve kat kuşakları.
                foreach (float x in new[] { -bx, bx }) k.Box(new Vector3(x, y0 + H * 0.5f, hd + jut), new Vector3(0.16f, H, 0.16f), m.wood);
                for (int i = 1; i <= floors; i++) k.Box(new Vector3(0, y0 + i * fh - 0.12f, hd + jut + 0.03f), new Vector3(bw + 0.1f, 0.2f, 0.12f), m.wood);
            }
            if (style == Style.Balkon)
                for (int i = 0; i < floors; i++) Balcony(k, front, W * 0.5f - 2.15f, W * 0.5f + 2.05f, i * fh + 0.1f, 1.15f, m, (seed & 1) == 0);
            if (style == Style.Balkon)
                for (int i = 0; i < floors; i++) foreach (float x in new[] { -1.3f, 0f, 1.2f }) FlowerBox(k, front, W * 0.5f + x, i * fh + 0.98f, 1.15f, 0.9f, m, rng);
            if (style == Style.Klasik)
            {
                Balcony(k, front, W * 0.5f - 0.95f, W * 0.5f + 0.95f, 0.1f, 0.7f, m, false);
                foreach (float s in new[] { -0.7f, 0.7f }) On(k, front, W * 0.5f + s, -0.18f, 0.22f, 0.14f, 0.3f, 0.44f, m.accent);
                foreach (var o in holes)
                {
                    if (o.door) continue;
                    FlowerBox(k, front, o.x + o.w * 0.5f, o.y - 0.02f, 0.08f, 1f, m, rng);
                    // Pencere üstünde üçgen alınlık.
                    float px = o.x + o.w * 0.5f, py = o.y + o.h + 0.24f;
                    k.Quad(front.P(px - 0.72f, py, 0.12f), front.P(px + 0.72f, py, 0.12f), front.P(px, py + 0.3f, 0.12f), front.P(px, py + 0.3f, 0.12f), m.accent);
                    k.Quad(front.P(px - 0.72f, py, 0f), front.P(px - 0.72f, py, 0.12f), front.P(px, py + 0.3f, 0.12f), front.P(px, py + 0.3f, 0f), m.accent);
                    k.Quad(front.P(px + 0.72f, py, 0.12f), front.P(px + 0.72f, py, 0f), front.P(px, py + 0.3f, 0f), front.P(px, py + 0.3f, 0.12f), m.accent);
                }
            }
            // Saçak altı konsolları ve cephe fenerleri.
            for (float x = -hw + 0.2f; x < hw; x += 0.5f) k.Box(new Vector3(x, top - 0.2f, hd + jut * (style == Style.Cumba && Mathf.Abs(x) < bw * 0.5f ? 1f : 0f) + 0.16f), new Vector3(0.1f, 0.18f, 0.26f), m.accent);
            foreach (float x in new[] { -hw + 0.35f, hw - 0.35f }) WallLantern(k, new Vector3(x, y0 + 0.75f, hd), Vector3.forward, m);

            // Arka cephe: mutfak balkonu, küçük pencereler, klimalar, borular.
            var back = F(new Vector3(-hw, y0, -hd), Vector3.back);
            var rear = new List<Hole>();
            for (int i = 0; i < floors; i++)
            {
                float y = i * fh;
                rear.Add(new Hole { x = W * 0.2f - 0.55f, y = y + 0.95f, w = 1.1f, h = 1.35f });
                rear.Add(new Hole { x = W * 0.5f - 0.45f, y = y + 0.12f, w = 0.9f, h = 2.15f, door = true });
                rear.Add(new Hole { x = W * 0.82f - 0.3f, y = y + 1.35f, w = 0.6f, h = 0.8f });
            }
            Wall(k, back, W, H, rear, m.wall);
            foreach (var o in rear) Window(k, back, o, m, rng, false, false);
            for (int i = 0; i < floors; i++)
            {
                Balcony(k, back, W * 0.5f - 0.9f, W * 0.5f + 1.1f, i * fh + 0.1f, 0.95f, m, false);
                AirCon(k, back, W * 0.2f, i * fh + 0.42f, m);
            }
            k.Pipe(new Vector3(-hw + 0.3f, 0.1f, -hd - 0.08f), new Vector3(-hw + 0.3f, top, -hd - 0.08f), 0.06f, 0.06f, m.metal);
            k.Pipe(new Vector3(hw - 0.15f, 0.1f, hd + 0.07f), new Vector3(hw - 0.15f, top, hd + 0.07f), 0.05f, 0.05f, m.metal);

            // Yan duvarlar: bitişik nizam olduğu için az pencereli.
            foreach (float s in new[] { -1f, 1f })
            {
                var f = s > 0 ? F(new Vector3(hw, y0, -hd), Vector3.right) : F(new Vector3(-hw, y0, hd), Vector3.left);
                var hs = new List<Hole>();
                for (int i = 0; i < floors; i++) hs.Add(new Hole { x = D * 0.5f - 0.5f, y = i * fh + 0.95f, w = 1f, h = 1.35f });
                Wall(k, f, D, H, hs, m.wall);
                foreach (var o in hs) Window(k, f, o, m, rng, false, false);
            }

            // Zemin kat üstü kornişi ve kat silmeleri.
            k.Box(new Vector3(0, y0 - 0.02f, 0), new Vector3(W + 0.3f, 0.2f, D + 0.3f), m.accent);
            k.Box(new Vector3(0, y0 + 0.11f, 0), new Vector3(W + 0.16f, 0.08f, D + 0.16f), m.concrete);
            if (style == Style.Klasik) for (int i = 1; i < floors; i++) k.Box(new Vector3(0, y0 + i * fh, 0), new Vector3(W + 0.14f, 0.16f, D + 0.14f), m.accent);
            if (style == Style.Klasik)
                foreach (float x in new[] { -hw + 0.12f, hw - 0.12f })
                    for (float y = y0 + 0.35f; y < top - 0.3f; y += 0.62f) k.Box(new Vector3(x, y, hd + 0.01f), new Vector3(0.42f, 0.5f, 0.08f), m.accent);

            k.Box(new Vector3(0, top - 0.1f, 0), new Vector3(W + 0.2f, 0.22f, D + 0.2f), m.accent);
            if (tiles)
            {
                TileRoof(k, -hw, hw, -hd, hd + jut, top + 0.05f, 0.5f, 0.42f, false, m, m.wall);
                Chimney(k, new Vector3(hw * 0.45f, top + 0.3f, -hd * 0.45f), 1.9f, m, m.wall);
                Dish(k, new Vector3(-hw * 0.35f, top + 0.9f, -hd * 0.45f), m);
            }
            else FlatRoof(k, -hw, hw, -hd, hd, top, m);
            Emit(k, "Daireler", parent);
        }

        // ------------------------------------------------------------ Müstakil ev

        /// <summary>İki katlı ev: ana gövde, tek katlı yan kanat, sundurma, baca, panjurlu pencereler.</summary>
        public static GameObject House(Transform parent, int seed, Mats m)
        {
            var k = new Kit();
            var rng = new Random(seed * 31 + 5);
            bool mirror = seed % 2 == 0, gable = seed % 3 != 0;
            float s = mirror ? -1f : 1f;
            const float W = 7.2f, D = 6.6f, fh = 2.85f, plinth = 0.45f, H = fh * 2;
            float hw = W * 0.5f, hd = D * 0.5f, cx = -1.3f * s;
            float x0 = cx - hw, x1 = cx + hw;

            void Body(float ax, float bx, float az, float bz, float h, List<Hole> f, List<Hole> b, List<Hole> l, List<Hole> r)
            {
                foreach (var (face, w, hs) in new[]
                {
                    (F(new Vector3(bx, plinth, bz), Vector3.forward), bx - ax, f), (F(new Vector3(ax, plinth, az), Vector3.back), bx - ax, b),
                    (F(new Vector3(ax, plinth, bz), Vector3.left), bz - az, l), (F(new Vector3(bx, plinth, az), Vector3.right), bz - az, r),
                })
                {
                    Wall(k, face, w, h, hs, m.wall);
                    foreach (var o in hs)
                    {
                        if (o.door && o.lit) Entrance(k, face, o, m);
                        else
                        {
                            Window(k, face, o, m, rng, false, o.w > 0.9f && o.y > 0.3f);
                            if (ReferenceEquals(hs, f)) FlowerBox(k, face, o.x + o.w * 0.5f, o.y - 0.16f, 0.02f, o.w, m, rng);
                        }
                    }
                }
                k.Box(new Vector3((ax + bx) * 0.5f, plinth * 0.5f, (az + bz) * 0.5f), new Vector3(bx - ax + 0.14f, plinth, bz - az + 0.14f), m.stone);
            }
            Hole Win(float x, float y, float w = 1.1f, float h = 1.35f) => new Hole { x = x - w * 0.5f, y = y, w = w, h = h };

            float doorX = W * 0.5f;
            var front = new List<Hole>
            {
                new Hole { x = doorX - 0.55f, y = 0.02f, w = 1.1f, h = 2.2f, door = true, lit = true },
                Win(W * 0.17f, 0.85f), Win(W * 0.83f, 0.85f), Win(W * 0.17f, fh + 0.85f), Win(W * 0.5f, fh + 0.85f), Win(W * 0.83f, fh + 0.85f),
            };
            var rear = new List<Hole> { Win(W * 0.25f, 0.85f), Win(W * 0.72f, 0.85f, 1.6f), Win(W * 0.25f, fh + 0.85f), Win(W * 0.75f, fh + 0.85f) };
            var side = new List<Hole> { Win(D * 0.3f, fh + 0.85f), Win(D * 0.72f, fh + 0.85f) };
            var sideLow = new List<Hole>(side) { Win(D * 0.3f, 0.85f), Win(D * 0.72f, 0.85f) };
            Body(x0, x1, -hd, hd, H, front, rear, mirror ? side : sideLow, mirror ? sideLow : side);
            k.Box(new Vector3(cx, plinth + fh, 0), new Vector3(W + 0.08f, 0.14f, D + 0.08f), m.accent);
            TileRoof(k, x0, x1, -hd, hd, plinth + H + 0.05f, 0.62f, 0.5f, gable, m, m.wall);
            Chimney(k, new Vector3(cx + 1.7f * s, plinth + H + 0.6f, -1f), 2.4f, m, m.stone);

            // Yan kanat (tek kat).
            float wx0 = mirror ? x0 - 3.4f : x1, wx1 = mirror ? x0 : x1 + 3.4f, wz0 = -hd + 0.3f, wz1 = hd - 1.7f;
            var none = new List<Hole>();
            var end = new List<Hole> { Win((wz1 - wz0) * 0.5f, 0.85f, 1.5f) };
            Body(wx0, wx1, wz0, wz1, fh - 0.1f, new List<Hole> { Win(1.7f, 0.75f, 1.8f, 1.45f) }, new List<Hole> { Win(1.7f, 0.85f) }, mirror ? end : none, mirror ? none : end);
            TileRoof(k, wx0 - (mirror ? 0 : 0.4f), wx1 + (mirror ? 0.4f : 0), wz0, wz1, plinth + fh - 0.05f, 0.5f, 0.35f, false, m, m.wall);

            // Sundurma: ahşap direkler, küçük kiremit çatı, basamaklar.
            float px = cx, pz = hd;
            k.Box(new Vector3(px, plinth * 0.5f, pz + 0.85f), new Vector3(3f, plinth, 1.7f), m.stone);
            for (int i = 0; i < 2; i++) k.Box(new Vector3(px, plinth * (i == 0 ? 0.33f : 0.17f), pz + 1.85f + i * 0.3f), new Vector3(1.6f, plinth * (i == 0 ? 0.66f : 0.33f), 0.32f), m.stone);
            foreach (float x in new[] { -1.35f, 1.35f })
            {
                k.Box(new Vector3(px + x, plinth + 1.2f, pz + 1.5f), new Vector3(0.15f, 2.4f, 0.15f), m.wood);
                Rail(k, new Vector3(px + x, plinth, pz + 0.05f), new Vector3(px + x, plinth, pz + 1.5f), 0.9f, m);
            }
            k.Box(new Vector3(px, plinth + 2.42f, pz + 0.8f), new Vector3(3f, 0.16f, 1.6f), m.wood);
            TileRoof(k, px - 1.45f, px + 1.45f, pz - 0.3f, pz + 1.55f, plinth + 2.52f, 0.45f, 0.15f, false, m, m.wall);
            k.Pipe(new Vector3(x0 + 0.1f, 0.1f, hd + 0.08f), new Vector3(x0 + 0.1f, plinth + H, hd + 0.08f), 0.05f, 0.05f, m.metal);
            foreach (float x in new[] { -0.95f, 0.95f }) WallLantern(k, new Vector3(px + x, plinth + 2.15f, hd), Vector3.forward, m);
            AirCon(k, F(new Vector3(x0, 0, -hd), Vector3.back), W * 0.5f, plinth + 2.3f, m);
            return Emit(k, "Ev", parent);
        }

        static void Entrance(Kit k, Face f, Hole o, Mats m)
        {
            float cx = o.x + o.w * 0.5f, d = -Reveal + 0.06f;
            On(k, f, cx, o.y + o.h * 0.5f, d, o.w, o.h, 0.06f, m.wood);
            foreach (float y in new[] { 0.45f, 1.15f }) foreach (float x in new[] { -0.24f, 0.24f }) On(k, f, cx + x, o.y + y, d + 0.04f, 0.36f, 0.5f, 0.03f, m.wood);
            On(k, f, cx, o.y + 1.78f, d + 0.035f, o.w - 0.24f, 0.45f, 0.02f, m.glass);
            On(k, f, cx + 0.42f, o.y + 1.0f, d + 0.07f, 0.04f, 0.22f, 0.05f, m.metal);
        }

        // ------------------------------------------------------------ Belediye

        /// <summary>Üç katlı taş kamu binası: sütunlu giriş, kemer yerine alınlık, sıra pencereler, kırma çatı.</summary>
        public static GameObject TownHall(Transform parent, float W, float D, Mats m)
        {
            var k = new Kit();
            var rng = new Random(77);
            const float fh = 3.7f, plinth = 0.9f;
            float hw = W * 0.5f, hd = D * 0.5f, H = fh * 3;
            int n = Mathf.RoundToInt(W / 2.6f);
            if (n % 2 == 0) n--;
            void Side(Face f, float w, int count, bool door)
            {
                var hs = new List<Hole>();
                for (int fl = 0; fl < 3; fl++)
                    for (int i = 0; i < count; i++)
                    {
                        float x = w * (i + 0.5f) / count;
                        bool mid = door && fl == 0 && Mathf.Abs(i - count / 2) <= 1;
                        hs.Add(mid ? new Hole { x = x - 0.8f, y = 0.02f, w = 1.6f, h = 2.8f, door = true } : new Hole { x = x - 0.6f, y = fl * fh + 1f, w = 1.2f, h = 2f });
                    }
                Wall(k, f, w, H, hs, m.wall);
                foreach (var o in hs) Window(k, f, o, m, rng, !o.door, false);
            }
            Side(F(new Vector3(hw, plinth, hd), Vector3.forward), W, n, true);
            Side(F(new Vector3(-hw, plinth, -hd), Vector3.back), W, n, false);
            Side(F(new Vector3(-hw, plinth, hd), Vector3.left), D, Mathf.Max(2, Mathf.RoundToInt(D / 2.8f)), false);
            Side(F(new Vector3(hw, plinth, -hd), Vector3.right), D, Mathf.Max(2, Mathf.RoundToInt(D / 2.8f)), false);
            k.Box(new Vector3(0, plinth * 0.5f, 0), new Vector3(W + 0.3f, plinth, D + 0.3f), m.stone);
            foreach (float y in new[] { plinth + fh, plinth + 2 * fh }) k.Box(new Vector3(0, y + 0.1f, 0), new Vector3(W + 0.24f, 0.24f, D + 0.24f), m.accent);
            k.Box(new Vector3(0, plinth + H - 0.1f, 0), new Vector3(W + 0.4f, 0.5f, D + 0.4f), m.accent);
            k.Box(new Vector3(0, plinth + H + 0.2f, 0), new Vector3(W + 0.9f, 0.16f, D + 0.9f), m.accent);
            for (float x = -hw; x <= hw; x += 0.6f) foreach (float z in new[] { hd + 0.28f, -hd - 0.28f }) k.Box(new Vector3(x, plinth + H + 0.05f, z), new Vector3(0.22f, 0.18f, 0.24f), m.accent);
            TileRoof(k, -hw, hw, -hd, hd, plinth + H + 0.32f, 0.42f, 0.55f, false, m, m.wall);
            // Sütunlu giriş.
            float pw = 8.4f, pd = 2.8f, ph = plinth + fh + 0.1f;
            k.Box(new Vector3(0, plinth * 0.5f, hd + pd * 0.5f), new Vector3(pw, plinth, pd), m.stone);
            for (int i = 0; i < 5; i++) k.Box(new Vector3(0, plinth * (5 - i) / 12f, hd + pd + 0.17f + i * 0.34f), new Vector3(pw - 1f, plinth * (5 - i) / 6f, 0.35f), m.stone);
            for (int i = 0; i < 4; i++)
            {
                float x = -pw * 0.5f + 0.5f + (pw - 1f) * i / 3f;
                var foot = new Vector3(x, plinth, hd + pd - 0.5f);
                k.Box(foot + Vector3.up * 0.12f, new Vector3(0.75f, 0.24f, 0.75f), m.accent);
                k.Pipe(foot + Vector3.up * 0.24f, foot + Vector3.up * (fh - 0.35f), 0.29f, 0.24f, m.accent, 20);
                k.Box(foot + Vector3.up * (fh - 0.22f), new Vector3(0.7f, 0.26f, 0.7f), m.accent);
            }
            k.Box(new Vector3(0, ph + 0.4f, hd + pd * 0.5f), new Vector3(pw + 0.3f, 1.1f, pd + 0.2f), m.accent);
            k.Box(new Vector3(0, ph + 1.0f, hd + pd * 0.5f), new Vector3(pw + 0.6f, 0.14f, pd + 0.45f), m.stone);
            foreach (var (a, b) in new[]
            {
                (new Vector3(-pw * 0.5f, ph + 1.05f, hd + 0.1f), new Vector3(-pw * 0.5f, ph + 1.05f, hd + pd)),
                (new Vector3(pw * 0.5f, ph + 1.05f, hd + 0.1f), new Vector3(pw * 0.5f, ph + 1.05f, hd + pd)),
                (new Vector3(-pw * 0.5f, ph + 1.05f, hd + pd), new Vector3(pw * 0.5f, ph + 1.05f, hd + pd)),
            }) Rail(k, a, b, 0.95f, m);
            // Köşe taşları.
            foreach (float x in new[] { -hw, hw }) foreach (float z in new[] { -hd, hd })
                for (int i = 0; i < (int)(H / 0.55f); i++) k.Box(new Vector3(x - Mathf.Sign(x) * 0.25f, plinth + 0.27f + i * 0.55f, z - Mathf.Sign(z) * 0.25f), new Vector3(i % 2 == 0 ? 0.74f : 0.6f, 0.49f, i % 2 == 0 ? 0.6f : 0.74f), m.accent);
            // Üst katlarda pencere aralarına plastrlar.
            float step = W / n;
            for (int i = -2; i <= 2; i++)
            {
                if (i == 0) continue;
                float x = (i > 0 ? i - 0.5f : i + 0.5f) * step;
                k.Box(new Vector3(x, plinth + fh * 2f + 0.1f, hd + 0.06f), new Vector3(0.42f, fh * 2f - 0.5f, 0.16f), m.accent);
                k.Box(new Vector3(x, plinth + fh * 3f - 0.4f, hd + 0.1f), new Vector3(0.6f, 0.22f, 0.26f), m.accent);
            }
            // Çatı önünde saatli üçgen alınlık.
            float gy = plinth + H + 0.3f, gw = step * 2f + 0.5f, gz = hd + 0.6f, gh = 2.5f;
            void Tri(float hwid, float y, float h, float z, Material mt) => k.Quad(new Vector3(hwid, y, z), new Vector3(-hwid, y, z), new Vector3(0, y + h, z), new Vector3(0, y + h, z), mt);
            Tri(gw, gy, gh, gz, m.wall);
            foreach (float s in new[] { -1f, 1f })
            {
                var lo = new Vector3(s * (gw + 0.3f), gy, 0); var hi = new Vector3(0, gy + gh + 0.12f, 0); var d = hi - lo;
                k.Box((lo + hi) * 0.5f + new Vector3(0, 0, gz + 0.02f), new Vector3(d.magnitude, 0.24f, 0.4f), Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), m.accent);
                Vector3 a = new Vector3(s * (gw + 0.3f), gy + 0.05f, gz), b = new Vector3(0, gy + gh + 0.2f, gz), back = new Vector3(0, 0, -gz + 0.5f);
                if (s > 0) k.Quad(a, a + back, b + back, b, m.roof); else k.Quad(a + back, a, b, b + back, m.roof);
            }
            k.Box(new Vector3(0, gy, gz), new Vector3(gw * 2f + 0.7f, 0.24f, 0.42f), m.accent);
            var clock = new Vector3(0, gy + 1.0f, gz);
            k.Pipe(clock, clock + Vector3.forward * 0.12f, 0.72f, 0.72f, m.iron, 28);
            k.Pipe(clock + Vector3.forward * 0.12f, clock + Vector3.forward * 0.121f, 0.72f, 0f, m.iron, 28);
            k.Pipe(clock + Vector3.forward * 0.13f, clock + Vector3.forward * 0.131f, 0.62f, 0f, m.frame, 28);
            for (int i = 0; i < 12; i++) { var q = Quaternion.Euler(0, 0, i * 30f); k.Box(clock + q * new Vector3(0, 0.52f, 0) + Vector3.forward * 0.14f, new Vector3(0.04f, 0.12f, 0.02f), q, m.iron); }
            foreach (var (an, l, w) in new[] { (60f, 0.3f, 0.06f), (-60f, 0.45f, 0.04f) }) { var q = Quaternion.Euler(0, 0, an); k.Box(clock + q * new Vector3(0, l * 0.5f, 0) + Vector3.forward * 0.15f, new Vector3(w, l, 0.02f), q, m.iron); }
            foreach (float x in new[] { -pw * 0.5f - 0.7f, pw * 0.5f + 0.7f }) WallLantern(k, new Vector3(x, plinth + 2.9f, hd), Vector3.forward, m);
            return Emit(k, "Belediye", parent);
        }

        // ------------------------------------------------------------ Çit

        /// <summary>Bahçe çiti: alçak taş duvar üstünde demir parmaklık (low = false) ya da direkli ahşap korkuluk.</summary>
        public static void Fence(Kit k, Vector3 a, Vector3 b, bool rustic, Mats m)
        {
            var d = b - a;
            float len = d.magnitude;
            var q = Quaternion.LookRotation(d / len);
            int posts = Mathf.Max(1, Mathf.RoundToInt(len / (rustic ? 2.2f : 2.6f)));
            for (int i = 0; i <= posts; i++)
            {
                var p = a + d * (i / (float)posts);
                if (rustic) k.Box(p + Vector3.up * 0.55f, new Vector3(0.13f, 1.1f, 0.13f), q, m.wood);
                else
                {
                    k.Box(p + Vector3.up * 0.65f, new Vector3(0.34f, 1.3f, 0.34f), q, m.stone);
                    k.Box(p + Vector3.up * 1.33f, new Vector3(0.44f, 0.08f, 0.44f), q, m.concrete);
                }
            }
            var mid = (a + b) * 0.5f;
            if (rustic) foreach (float y in new[] { 0.45f, 0.88f }) k.Box(mid + Vector3.up * y, new Vector3(0.05f, 0.13f, len), q, m.wood);
            else
            {
                k.Box(mid + Vector3.up * 0.22f, new Vector3(0.22f, 0.44f, len), q, m.stone);
                k.Box(mid + Vector3.up * 0.46f, new Vector3(0.3f, 0.06f, len), q, m.concrete);
                k.Box(mid + Vector3.up * 1.14f, new Vector3(0.04f, 0.04f, len), q, m.iron);
                int n = Mathf.RoundToInt(len / 0.2f);
                for (int i = 0; i < n; i++) k.Box(a + d * ((i + 0.5f) / n) + Vector3.up * 0.85f, new Vector3(0.022f, 0.75f, 0.022f), q, m.iron);
            }
        }

        /// <summary>Kutu kutu kurulmuş parçaları malzeme başına tek ağda toplar (çizim sayısı düşer).</summary>
        public static void Merge(Transform root, Predicate<Transform> keep)
        {
            var k = new Kit();
            var gone = new List<GameObject>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.transform.parent != root || keep(mf.transform)) continue;
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || r.sharedMaterials.Length != 1 || r.sharedMaterial == null) continue;
                k.Add(mf.sharedMesh, root.worldToLocalMatrix * mf.transform.localToWorldMatrix, r.sharedMaterial);
                gone.Add(mf.gameObject);
            }
            if (gone.Count == 0) return;
            foreach (var g in gone) UnityEngine.Object.DestroyImmediate(g);
            Emit(k, "ZeminKat", root);
        }
    }
}
