using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace CityRise.EditorTools
{
    /// <summary>İleri aşama işletmelerinin binaları (restoran, otel, fabrika) ve ürün modelleri.</summary>
    public static partial class RealBuilding
    {
        // ------------------------------------------------------------ Restoran

        /// <summary>Zemin katın üstüne geniş kiremit çatı; önünde ışık zincirli bahçe ve masalar.</summary>
        public static void Restaurant(Transform parent, float W, float D, float y0, float garden, Material cloth, Mats m)
        {
            var k = new Kit();
            var rng = new Random(5);
            float hw = W * 0.5f, hd = D * 0.5f;
            k.Box(new Vector3(0, y0 - 0.02f, 0), new Vector3(W + 0.3f, 0.24f, D + 0.3f), m.accent);
            for (float x = -hw + 0.2f; x < hw; x += 0.6f) k.Box(new Vector3(x, y0 - 0.2f, hd + 0.3f), new Vector3(0.12f, 0.16f, 0.5f), m.wood);
            TileRoof(k, -hw, hw, -hd, hd, y0 + 0.12f, 0.55f, 0.7f, false, m, m.wall);
            Chimney(k, new Vector3(-hw * 0.5f, y0 + 0.6f, -1f), 2.7f, m, m.stone);
            Chimney(k, new Vector3(hw * 0.55f, y0 + 0.6f, -1f), 2.4f, m, m.stone);
            foreach (float x in new[] { -hw + 0.3f, hw - 0.3f }) WallLantern(k, new Vector3(x, 3.4f, hd), Vector3.forward, m);

            // Bahçe: alçak taş duvar, direkler arasında sarkan ampul zinciri.
            float z1 = hd + garden - 0.3f, z0 = hd + 1.4f;
            foreach (float s in new[] { -1f, 1f })
            {
                k.Box(new Vector3(s * hw, 0.3f, (z0 + z1) * 0.5f), new Vector3(0.3f, 0.6f, z1 - z0), m.stone);
                k.Box(new Vector3(s * (hw + 1.5f) * 0.5f, 0.3f, z1), new Vector3(hw - 1.5f, 0.6f, 0.3f), m.stone);
                for (float z = z0 + 0.2f; z < z1; z += 0.28f) k.Ball(new Vector3(s * hw, 0.68f, z), 0.17f + 0.04f * (float)rng.NextDouble(), m.leaf, 6);
                for (float x = 1.7f; x < hw; x += 0.28f) k.Ball(new Vector3(s * x, 0.68f, z1), 0.17f + 0.04f * (float)rng.NextDouble(), rng.NextDouble() < 0.2 ? m.bloom : m.leaf, 6);
            }
            foreach (float x in new[] { -hw, 0f, hw })
            {
                var top = new Vector3(x, 3.5f, x == 0f ? z1 + 0.05f : z1);
                if (x != 0f) k.Pipe(new Vector3(x, 0, z1), top, 0.05f, 0.04f, m.iron, 8);
                var wall = new Vector3(x * 0.96f, 4.3f, hd + 0.1f);
                Garland(k, wall, x != 0f ? top : new Vector3(0, 3.1f, z1), m);
            }
            Garland(k, new Vector3(-hw, 3.5f, z1), new Vector3(hw, 3.5f, z1), m);
            Emit(k, "Restoran", parent);

            var set = CafeSet(cloth, m);
            set.transform.SetParent(parent, false);
            int n = 0;
            foreach (float x in new[] { -hw + 2f, hw - 2f, -hw + 4.6f, hw - 4.6f })
            {
                var go = n == 0 ? set : UnityEngine.Object.Instantiate(set, parent);
                go.name = "BahceMasasi";
                go.transform.localPosition = new Vector3(x, 0.16f, hd + garden * 0.56f + (n >= 2 ? 0.7f : 0f));
                go.transform.localRotation = Quaternion.Euler(0, 30f * n, 0);
                n++;
            }
        }

        static void Garland(Kit k, Vector3 a, Vector3 b, Mats m)
        {
            int n = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(a, b) / 0.55f));
            Vector3 P(float t) => Vector3.Lerp(a, b, t) - Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.45f;
            for (int i = 0; i < n; i++)
            {
                k.Pipe(P(i / (float)n), P((i + 1) / (float)n), 0.012f, 0.012f, m.iron, 4);
                if (i > 0) k.Ball(P(i / (float)n) - Vector3.up * 0.07f, 0.06f, m.glow, 6);
            }
        }

        // ------------------------------------------------------------ Otel

        /// <summary>Zemin katın üstündeki oda katları: her odada Fransız balkon, köşe taşları, geri çekik çatı katı ve teras.</summary>
        public static float Hotel(Transform parent, float W, float D, float y0, int floors, Mats m)
        {
            var k = new Kit();
            var rng = new Random(404);
            const float fh = 3.0f;
            float hw = W * 0.5f, hd = D * 0.5f, H = floors * fh, top = y0 + H;
            int n = 6;
            float step = W / n;

            var front = F(new Vector3(hw, y0, hd), Vector3.forward);
            var hs = new List<Hole>();
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < n; i++) hs.Add(new Hole { x = step * (i + 0.5f) - 0.6f, y = f * fh + 0.14f, w = 1.2f, h = 2.25f, door = true });
            Wall(k, front, W, H, hs, m.wall);
            foreach (var o in hs)
            {
                Window(k, front, o, m, rng, true, false);
                float c = o.x + o.w * 0.5f;
                Balcony(k, front, c - 0.85f, c + 0.85f, o.y - 0.02f, 0.65f, m, false);
                if (rng.NextDouble() < 0.6) FlowerBox(k, front, c, o.y + 0.72f, 0.65f, 1.3f, m, rng);
            }
            var back = F(new Vector3(-hw, y0, -hd), Vector3.back);
            var bs = new List<Hole>();
            for (int f = 0; f < floors; f++)
                for (int i = 0; i < n; i++) bs.Add(new Hole { x = step * (i + 0.5f) - 0.55f, y = f * fh + 0.9f, w = 1.1f, h = 1.45f });
            Wall(k, back, W, H, bs, m.wall);
            foreach (var o in bs)
            {
                Window(k, back, o, m, rng, false, false);
                if (rng.NextDouble() < 0.5) AirCon(k, back, o.x + o.w * 0.5f, o.y - 0.45f, m);
            }
            foreach (float s in new[] { -1f, 1f })
            {
                var face = s > 0 ? F(new Vector3(hw, y0, -hd), Vector3.right) : F(new Vector3(-hw, y0, hd), Vector3.left);
                var ss = new List<Hole>();
                for (int f = 0; f < floors; f++)
                    for (int i = 0; i < 3; i++) ss.Add(new Hole { x = D * (i + 0.5f) / 3f - 0.55f, y = f * fh + 0.9f, w = 1.1f, h = 1.45f });
                Wall(k, face, D, H, ss, m.wall);
                foreach (var o in ss) Window(k, face, o, m, rng, true, false);
            }
            // Silmeler, köşe taşları, saçak.
            k.Box(new Vector3(0, y0, 0), new Vector3(W + 0.4f, 0.26f, D + 0.4f), m.accent);
            for (int f = 1; f < floors; f++) k.Box(new Vector3(0, y0 + f * fh, 0), new Vector3(W + 0.16f, 0.14f, D + 0.16f), m.accent);
            foreach (float x in new[] { -hw, hw }) foreach (float z in new[] { -hd, hd })
                for (int i = 0; i < (int)(H / 0.6f); i++)
                    k.Box(new Vector3(x - Mathf.Sign(x) * 0.22f, y0 + 0.42f + i * 0.6f, z - Mathf.Sign(z) * 0.22f), new Vector3(i % 2 == 0 ? 0.62f : 0.5f, 0.52f, i % 2 == 0 ? 0.5f : 0.62f), m.accent);
            k.Box(new Vector3(0, top + 0.02f, 0), new Vector3(W + 0.8f, 0.24f, D + 0.8f), m.accent);
            for (float x = -hw; x <= hw; x += 0.55f) foreach (float z in new[] { -hd - 0.22f, hd + 0.22f }) k.Box(new Vector3(x, top - 0.2f, z), new Vector3(0.16f, 0.24f, 0.32f), m.accent);

            // Geri çekik çatı katı: camlı teras restoranı ve kiremit çatı.
            const float ph = 2.9f;
            float px = hw - 1.6f, pz = hd - 1.7f;
            k.Box(new Vector3(0, top + 0.17f, 0), new Vector3(W, 0.08f, D), m.concrete);
            var pf = F(new Vector3(px, top + 0.2f, pz), Vector3.forward);
            var ps = new List<Hole>();
            for (int i = 0; i < 5; i++) ps.Add(new Hole { x = px * 2f * (i + 0.5f) / 5f - 0.85f, y = 0.1f, w = 1.7f, h = 2.3f, door = true });
            Wall(k, pf, px * 2f, ph, ps, m.wall);
            foreach (var o in ps) Window(k, pf, o, m, rng, false, false);
            Wall(k, F(new Vector3(-px, top + 0.2f, -hd + 0.8f), Vector3.back), px * 2f, ph, new List<Hole>(), m.wall);
            foreach (float s in new[] { -1f, 1f })
                Wall(k, s > 0 ? F(new Vector3(px, top + 0.2f, -hd + 0.8f), Vector3.right) : F(new Vector3(-px, top + 0.2f, pz), Vector3.left), pz + hd - 0.8f, ph, new List<Hole>(), m.wall);
            TileRoof(k, -px, px, -hd + 0.8f, pz, top + 0.2f + ph, 0.42f, 0.5f, false, m, m.wall);
            Vector3 A = new Vector3(-hw + 0.1f, top + 0.2f, -hd + 0.1f), B = new Vector3(-hw + 0.1f, top + 0.2f, hd - 0.1f), C = new Vector3(hw - 0.1f, top + 0.2f, hd - 0.1f), E1 = new Vector3(hw - 0.1f, top + 0.2f, -hd + 0.1f);
            Rail(k, A, B, 1.05f, m); Rail(k, B, C, 1.05f, m); Rail(k, C, E1, 1.05f, m); Rail(k, E1, A, 1.05f, m);

            // Kapı önü: kırmızı halı, bayrak direkleri, fenerler.
            k.Box(new Vector3(0, 0.175f, hd + 1.9f), new Vector3(1.7f, 0.02f, 2.6f), m.bloom);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 3; i++)
                {
                    var p = new Vector3(s * 1.15f, 0.16f, hd + 0.9f + i * 1.05f);
                    k.Pipe(p, p + Vector3.up * 0.95f, 0.035f, 0.035f, m.metal, 8);
                    k.Ball(p + Vector3.up * 1f, 0.06f, m.metal, 8);
                    if (i > 0) k.Pipe(p + Vector3.up * 0.88f, p + new Vector3(0, 0.88f, -1.05f), 0.025f, 0.025f, m.bloom, 6);
                }
                var root = new Vector3(s * (hw - 0.8f), y0 + 0.6f, hd + 0.1f);
                k.Pipe(root, root + new Vector3(0, 1.1f, 1.5f), 0.035f, 0.025f, m.metal, 8);
                k.Quad(root + new Vector3(0, 0.95f, 1.35f), root + new Vector3(0, 0.35f, 0.55f), root + new Vector3(0, -0.45f, 0.55f), root + new Vector3(0, 0.05f, 1.35f), m.bloom);
                k.Quad(root + new Vector3(0.01f, 0.35f, 0.55f), root + new Vector3(0.01f, 0.95f, 1.35f), root + new Vector3(0.01f, 0.05f, 1.35f), root + new Vector3(0.01f, -0.45f, 0.55f), m.bloom);
                WallLantern(k, new Vector3(s * (hw - 0.3f), 3.5f, hd), Vector3.forward, m);
            }
            // Çatı tabelasının ayakları ve ışık şeridi.
            foreach (float x in new[] { -2.4f, 0f, 2.4f }) k.Pipe(new Vector3(x, top + 0.2f, hd - 0.35f), new Vector3(x, top + 2.6f, hd - 0.35f), 0.05f, 0.05f, m.iron, 8);
            k.Box(new Vector3(0, top + 1.32f, hd - 0.2f), new Vector3(6.2f, 0.06f, 0.1f), m.glow);
            Emit(k, "Otel", parent);
            return top;
        }

        // ------------------------------------------------------------ Fabrika

        /// <summary>Tuğla üretim holü: testere dişi çatı, yükleme kapıları, idari giriş, silolar ve iki baca. Döner: baca ağızları.</summary>
        public static Vector3[] Factory(Transform parent, float W, float D, Mats m, Material door)
        {
            var k = new Kit();
            var rng = new Random(909);
            const float H = 6.6f;
            float hw = W * 0.5f, hd = D * 0.5f, front = hd - 2.6f, depth = front + hd;
            // Hol.
            Vector3 fl = new Vector3(hw, 0, front);
            var ff = F(fl, Vector3.forward);
            var docks = new List<Hole>();
            foreach (float x in new[] { W * 0.14f, W * 0.40f }) docks.Add(new Hole { x = x - 1.4f, y = 0.15f, w = 2.8f, h = 3.3f });
            Wall(k, ff, W, H, docks, m.wall);
            foreach (var o in docks)
            {
                // Sarmal metal kapı, sarı-siyah tamponlar.
                for (float y = 0.1f; y < o.h; y += 0.22f) On(k, ff, o.x + o.w * 0.5f, o.y + y, -0.13f, o.w, 0.2f, 0.05f, door);
                foreach (float s in new[] { 0f, 1f })
                {
                    On(k, ff, o.x + o.w * s, o.y + o.h * 0.5f, 0.04f, 0.16f, o.h, 0.12f, m.iron);
                    On(k, ff, o.x + o.w * s, 0.55f, 0.16f, 0.2f, 0.8f, 0.2f, m.glow);
                }
                On(k, ff, o.x + o.w * 0.5f, o.y + o.h + 0.1f, 0.04f, o.w + 0.3f, 0.2f, 0.14f, m.iron);
            }
            List<Hole> Row(float len)
            {
                var l = new List<Hole>();
                int c = Mathf.Max(2, Mathf.RoundToInt(len / 2.7f));
                for (int i = 0; i < c; i++) l.Add(new Hole { x = len * (i + 0.5f) / c - 0.8f, y = 2.4f, w = 1.6f, h = 2.5f });
                return l;
            }
            void Side(Face f, float len)
            {
                var l = Row(len);
                Wall(k, f, len, H, l, m.wall);
                foreach (var o in l)
                {
                    // Çok bölmeli demir fabrika penceresi.
                    k.Quad(f.P(o.x, o.y, -0.15f), f.P(o.x + o.w, o.y, -0.15f), f.P(o.x + o.w, o.y + o.h, -0.15f), f.P(o.x, o.y + o.h, -0.15f), rng.NextDouble() < 0.7 ? m.glass : m.glassDark);
                    for (int i = 0; i <= 4; i++) On(k, f, o.x + o.w * i / 4f, o.y + o.h * 0.5f, -0.12f, 0.05f, o.h, 0.06f, m.iron);
                    for (int i = 0; i <= 5; i++) On(k, f, o.x + o.w * 0.5f, o.y + o.h * i / 5f, -0.12f, o.w, 0.05f, 0.06f, m.iron);
                    On(k, f, o.x + o.w * 0.5f, o.y - 0.06f, 0.03f, o.w + 0.3f, 0.12f, 0.26f, m.concrete);
                    On(k, f, o.x + o.w * 0.5f, o.y + o.h + 0.12f, 0.02f, o.w + 0.4f, 0.24f, 0.1f, m.concrete);
                }
                // Tuğla payandalar.
                int c = l.Count;
                for (int i = 0; i <= c; i++) On(k, f, Mathf.Clamp(len * i / c, 0.2f, len - 0.2f), H * 0.5f, 0.06f, 0.4f, H, 0.16f, m.wall);
            }
            Side(F(new Vector3(-hw, 0, -hd), Vector3.back), W);
            Side(F(new Vector3(-hw, 0, front), Vector3.left), depth);
            Side(F(new Vector3(hw, 0, -hd), Vector3.right), depth);
            float zc = (front - hd) * 0.5f;
            k.Box(new Vector3(0, 0.25f, zc), new Vector3(W + 0.12f, 0.5f, depth + 0.12f), m.concrete);
            k.Box(new Vector3(0, H, zc), new Vector3(W + 0.36f, 0.26f, depth + 0.36f), m.concrete);

            // Testere dişi çatı: dik yüzü cam, eğimi metal.
            int teeth = 4;
            float tw = W / teeth, rise = 1.7f, ty = H + 0.13f;
            for (int i = 0; i < teeth; i++)
            {
                float a = -hw + i * tw, b = a + tw;
                Vector3 p0 = new Vector3(a, ty, front), p1 = new Vector3(b, ty, front), q0 = new Vector3(a, ty, -hd), q1 = new Vector3(b, ty, -hd);
                Vector3 up = Vector3.up * rise;
                k.Quad(q1, p1, p0 + up, q0 + up, door);
                k.Quad(p0, q0, q0 + up, p0 + up, m.glass);
                k.Quad(p1, p0, p0 + up, p0 + up, m.wall);
                k.Quad(q0, q1, q0 + up, q0 + up, m.wall);
                for (float z = -hd; z <= front + 0.01f; z += depth / 7f) k.Box(new Vector3(a - 0.02f, ty + rise * 0.5f, z), new Vector3(0.06f, rise, 0.07f), m.iron);
                k.Box(new Vector3(a, ty + rise, zc), new Vector3(0.22f, 0.12f, depth + 0.1f), m.iron);
                for (float z = -hd + 0.5f; z < front; z += 0.8f)
                {
                    var mid = new Vector3((a + b) * 0.5f, ty + rise * 0.5f + 0.03f, z);
                    k.Box(mid, new Vector3(Mathf.Sqrt(tw * tw + rise * rise), 0.05f, 0.05f), Quaternion.Euler(0, 0, -Mathf.Atan2(rise, tw) * Mathf.Rad2Deg), m.metal);
                }
            }

            // İdari giriş (cephenin batısında, öne çıkar): iki sıra pencere, cam kapı.
            float ow = 5.2f, od = 2.6f, oh = 5.4f, ox0 = -hw, ox1 = -hw + ow;
            var of = F(new Vector3(ox1, 0, hd), Vector3.forward);
            var os = new List<Hole> { new Hole { x = ow * 0.5f - 0.8f, y = 0.16f, w = 1.6f, h = 2.3f, door = true } };
            foreach (float x in new[] { 0.55f, ow - 1.55f }) os.Add(new Hole { x = x, y = 0.95f, w = 1f, h = 1.4f });
            for (int i = 0; i < 3; i++) os.Add(new Hole { x = 0.45f + i * 1.6f, y = 3.3f, w = 1.1f, h = 1.35f });
            Wall(k, of, ow, oh, os, m.accent);
            foreach (var o in os) Window(k, of, o, m, rng, false, false);
            Wall(k, F(new Vector3(ox1, 0, front), Vector3.right), od, oh, new List<Hole>(), m.accent);
            Wall(k, F(new Vector3(ox0, 0, hd), Vector3.left), od, oh, new List<Hole>(), m.accent);
            k.Box(new Vector3((ox0 + ox1) * 0.5f, oh + 0.06f, hd - od * 0.5f), new Vector3(ow + 0.3f, 0.2f, od + 0.3f), m.concrete);
            k.Box(new Vector3((ox0 + ox1) * 0.5f, 2.85f, hd + 0.6f), new Vector3(2.6f, 0.12f, 1.3f), m.concrete);
            foreach (float x in new[] { -1.1f, 1.1f }) k.Pipe(new Vector3((ox0 + ox1) * 0.5f + x, 0, hd + 1.1f), new Vector3((ox0 + ox1) * 0.5f + x, 2.8f, hd + 1.1f), 0.05f, 0.05f, m.iron, 8);

            // Bacalar ve silolar.
            var mouths = new List<Vector3>();
            foreach (var (x, h) in new[] { (hw - 1.4f, 15f), (hw - 3.6f, 13f) })
            {
                var p = new Vector3(x, 0, -hd - 0.75f);
                k.Box(p + Vector3.up * 0.9f, new Vector3(1.6f, 1.8f, 1.4f), m.wall);
                k.Pipe(p + Vector3.up * 1.8f, p + Vector3.up * h, 0.66f, 0.44f, m.wall, 18);
                foreach (float y in new[] { h * 0.55f, h - 1.2f }) k.Pipe(p + Vector3.up * y, p + Vector3.up * (y + 0.3f), 0.62f, 0.62f, m.concrete, 18);
                k.Pipe(p + Vector3.up * (h - 0.25f), p + Vector3.up * h, 0.56f, 0.56f, m.concrete, 18);
                k.Pipe(p + Vector3.up * h, p + Vector3.up * (h + 0.01f), 0.56f, 0f, m.iron, 18);
                mouths.Add(p + Vector3.up * h);
            }
            foreach (float x in new[] { -hw + 1.3f, -hw + 3.7f })
            {
                var p = new Vector3(x, 0, -hd - 1.15f);
                k.Pipe(p, p + Vector3.up * 7.4f, 1.05f, 1.05f, m.metal, 22);
                k.Pipe(p + Vector3.up * 7.4f, p + Vector3.up * 8.3f, 1.1f, 0.15f, m.metal, 22);
                for (float y = 0.9f; y < 7.4f; y += 1.05f) k.Pipe(p + Vector3.up * y, p + Vector3.up * (y + 0.08f), 1.09f, 1.09f, m.iron, 22);
            }
            Emit(k, "Fabrika", parent);
            return mouths.ToArray();
        }

        // ------------------------------------------------------------ Ürün modelleri

        /// <summary>Yeni işletmelerin ürünleri: yemek tabakları, otel yatakları, fabrika kolileri. Anahtar "gen/..." olarak kullanılır.</summary>
        public static Dictionary<string, GameObject> ProductModels(string dir, Mats m, Func<string, Color, float, Material> mat)
        {
            var result = new Dictionary<string, GameObject>();
            void Save(string key, Action<Kit> build)
            {
                var k = new Kit();
                build(k);
                var go = Emit(k, "Urun_" + key, null);
                result[key] = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{key}.prefab");
                UnityEngine.Object.DestroyImmediate(go);
            }
            void Disc(Kit k, float y, float r, Material a) => k.Pipe(Vector3.up * y, Vector3.up * (y + 0.0005f), r, 0f, a, 28);
            var china = mat("Porselen", new Color(0.95f, 0.95f, 0.93f), 0.85f);
            var meat = mat("KebapEti", new Color(0.36f, 0.16f, 0.08f), 0.45f);
            var rice = mat("Pilav", new Color(0.95f, 0.9f, 0.74f), 0.25f);
            var tomato = mat("DomatesKirmizi", new Color(0.78f, 0.12f, 0.07f), 0.7f);
            var dough = mat("Hamur", new Color(0.83f, 0.6f, 0.34f), 0.2f);
            var topping = mat("LahmacunHarci", new Color(0.62f, 0.2f, 0.09f), 0.35f);
            var honey = mat("BaklavaKizarmis", new Color(0.8f, 0.46f, 0.12f), 0.75f);
            var pistachio = mat("Fistik", new Color(0.35f, 0.55f, 0.16f), 0.2f);
            var soup = mat("CorbaSarisi", new Color(0.86f, 0.48f, 0.12f), 0.7f);
            var card = mat("KoliKarton", new Color(0.66f, 0.48f, 0.3f), 0.1f);
            var tape = mat("KoliBant", new Color(0.82f, 0.71f, 0.5f), 0.6f);
            void Plate(Kit k, float r)
            {
                k.Pipe(Vector3.zero, Vector3.up * 0.018f, r * 0.62f, r, china, 28);
                Disc(k, 0.012f, r * 0.97f, china);
            }

            Save("corba", k =>
            {
                Plate(k, 0.14f);
                k.Pipe(Vector3.up * 0.014f, Vector3.up * 0.075f, 0.05f, 0.1f, china, 28);
                Disc(k, 0.066f, 0.095f, soup);
                k.Pipe(new Vector3(0.02f, 0.067f, 0.01f), new Vector3(0.02f, 0.069f, 0.01f), 0.022f, 0.018f, tomato, 10);
                for (int i = 0; i < 5; i++) k.Ball(new Vector3(-0.03f + 0.018f * i, 0.068f, -0.03f + 0.02f * (i % 3)), 0.006f, m.leaf, 5);
            });
            Save("kebap", k =>
            {
                Plate(k, 0.17f);
                foreach (float z in new[] { -0.05f, 0.0f })
                    for (int i = 0; i < 9; i++)
                        k.Pipe(new Vector3(-0.12f + i * 0.026f, 0.034f, z), new Vector3(-0.092f + i * 0.026f, 0.034f, z), i % 2 == 0 ? 0.021f : 0.017f, i % 2 == 0 ? 0.017f : 0.021f, meat, 10);
                for (int i = 0; i < 26; i++) k.Ball(new Vector3(-0.07f + (i % 6) * 0.017f, 0.02f + (i % 5) * 0.004f, 0.06f + (i / 6) * 0.014f), 0.014f, rice, 5);
                foreach (float x in new[] { 0.06f, 0.1f }) k.Ball(new Vector3(x, 0.034f, 0.07f), 0.022f, tomato, 10);
                for (int i = 0; i < 7; i++) k.Ball(new Vector3(0.08f + 0.01f * (i % 3), 0.024f, 0.03f + i * 0.004f), 0.011f, m.leaf, 5);
            });
            Save("lahmacun", k =>
            {
                Plate(k, 0.17f);
                k.Pipe(Vector3.up * 0.016f, Vector3.up * 0.026f, 0.155f, 0.15f, dough, 26);
                Disc(k, 0.026f, 0.15f, dough);
                Disc(k, 0.0275f, 0.132f, topping);
                var r = new Random(3);
                for (int i = 0; i < 46; i++)
                {
                    float a = (float)r.NextDouble() * 6.28f, d = 0.12f * Mathf.Sqrt((float)r.NextDouble());
                    k.Ball(new Vector3(Mathf.Cos(a) * d, 0.029f, Mathf.Sin(a) * d), 0.0045f + 0.003f * (float)r.NextDouble(), i % 3 == 0 ? m.leaf : i % 3 == 1 ? tomato : meat, 5);
                }
            });
            Save("baklava", k =>
            {
                Plate(k, 0.13f);
                for (int i = 0; i < 4; i++)
                {
                    var p = new Vector3((i % 2 - 0.5f) * 0.085f, 0.018f, (i / 2 - 0.5f) * 0.085f);
                    var q = Quaternion.Euler(0, 45f, 0);
                    for (int l = 0; l < 5; l++) k.Box(p + Vector3.up * (0.004f + l * 0.008f), new Vector3(0.054f - l * 0.001f, 0.0065f, 0.054f - l * 0.001f), q, l == 2 ? pistachio : honey);
                    for (int j = 0; j < 4; j++) k.Ball(p + new Vector3((j % 2 - 0.5f) * 0.014f, 0.042f, (j / 2 - 0.5f) * 0.014f), 0.007f, pistachio, 5);
                }
            });
            Save("ayran", k =>
            {
                k.Pipe(Vector3.zero, Vector3.up * 0.12f, 0.03f, 0.04f, mat("BakirBardak", new Color(0.78f, 0.42f, 0.22f), 0.85f), 20);
                k.Pipe(Vector3.up * 0.045f, Vector3.up * 0.05f, 0.036f, 0.036f, china, 20);
                for (int i = 0; i < 12; i++) k.Ball(new Vector3(Mathf.Cos(i * 2.4f) * 0.0085f * Mathf.Sqrt(i), 0.12f, Mathf.Sin(i * 2.4f) * 0.0085f * Mathf.Sqrt(i)), 0.012f, china, 6);
            });

            void Bed(string key, float w, Color cover, Color runner, bool canopy) => Save(key, k =>
            {
                var cov = mat("Ortu_" + key, cover, 0.15f); var run = mat("Sal_" + key, runner, 0.25f);
                float hw = w * 0.5f;
                k.Box(new Vector3(0, 0.2f, 0), new Vector3(w + 0.08f, 0.22f, 2.06f), m.wood);
                foreach (float x in new[] { -hw, hw }) foreach (float z in new[] { -0.98f, 0.98f }) k.Box(new Vector3(x, 0.06f, z), new Vector3(0.09f, 0.12f, 0.09f), m.wood);
                k.Box(new Vector3(0, 0.41f, 0), new Vector3(w, 0.2f, 2f), china);
                k.Box(new Vector3(0, 0.47f, -0.28f), new Vector3(w + 0.07f, 0.16f, 1.47f), cov);
                k.Box(new Vector3(0, 0.5f, 0.38f), new Vector3(w + 0.08f, 0.13f, 0.26f), china);
                k.Box(new Vector3(0, 0.5f, -0.68f), new Vector3(w + 0.1f, 0.13f, 0.46f), run);
                k.Box(new Vector3(0, 0.68f, 1.05f), new Vector3(w + 0.2f, 1.15f, 0.09f), m.wood);
                k.Box(new Vector3(0, 0.82f, 0.99f), new Vector3(w - 0.05f, 0.62f, 0.07f), run);
                int pn = w > 1.2f ? 2 : 1;
                for (int i = 0; i < pn; i++)
                {
                    float x = pn == 1 ? 0 : (i - 0.5f) * w * 0.48f;
                    k.Box(new Vector3(x, 0.62f, 0.78f), new Vector3(0.6f, 0.14f, 0.4f), Quaternion.Euler(-28f, 0, 0), china);
                    k.Box(new Vector3(x, 0.63f, 0.6f), new Vector3(0.4f, 0.11f, 0.3f), Quaternion.Euler(-38f, 0, 0), run);
                }
                if (!canopy) return;
                foreach (float x in new[] { -hw - 0.02f, hw + 0.02f }) foreach (float z in new[] { -1f, 1.02f }) k.Pipe(new Vector3(x, 0, z), new Vector3(x, 2.1f, z), 0.04f, 0.035f, m.wood, 10);
                foreach (float x in new[] { -hw - 0.02f, hw + 0.02f }) k.Box(new Vector3(x, 2.1f, 0), new Vector3(0.08f, 0.08f, 2.1f), m.wood);
                foreach (float z in new[] { -1f, 1.02f }) k.Box(new Vector3(0, 2.1f, z), new Vector3(w + 0.1f, 0.08f, 0.08f), m.wood);
                foreach (float x in new[] { -hw - 0.02f, hw + 0.02f }) k.Box(new Vector3(x, 1.2f, 0.92f), new Vector3(0.07f, 1.75f, 0.22f), run);
            });
            Bed("yatak_tek", 1.0f, new Color(0.72f, 0.77f, 0.8f), new Color(0.16f, 0.26f, 0.38f), false);
            Bed("yatak_cift", 1.7f, new Color(0.86f, 0.8f, 0.7f), new Color(0.42f, 0.26f, 0.16f), false);
            Bed("yatak_suit", 1.9f, new Color(0.9f, 0.86f, 0.78f), new Color(0.5f, 0.07f, 0.1f), true);
            Save("carsaf", k =>
            {
                for (int i = 0; i < 5; i++) k.Box(new Vector3(0, 0.035f + i * 0.066f, 0), new Vector3(0.46f - i % 2 * 0.02f, 0.06f, 0.34f), i == 2 ? mat("HavluMavi", new Color(0.45f, 0.6f, 0.72f), 0.1f) : china);
            });

            void Case(string key, Color label) => Save(key, k =>
            {
                k.Box(new Vector3(0, 0.15f, 0), new Vector3(0.44f, 0.3f, 0.32f), card);
                k.Box(new Vector3(0, 0.15f, 0), new Vector3(0.445f, 0.302f, 0.055f), tape);
                var l = mat("Etiket_" + key, label, 0.4f);
                foreach (float s in new[] { -1f, 1f })
                {
                    k.Box(new Vector3(0, 0.15f, s * 0.161f), new Vector3(0.3f, 0.17f, 0.004f), l);
                    k.Box(new Vector3(0, 0.17f, s * 0.164f), new Vector3(0.2f, 0.045f, 0.003f), china);
                    k.Box(new Vector3(s * 0.2215f, 0.15f, 0.09f), new Vector3(0.004f, 0.15f, 0.1f), l);
                }
                k.Box(new Vector3(0.13f, 0.3015f, 0.09f), new Vector3(0.14f, 0.003f, 0.1f), l);
            });
            Case("koli_salca", new Color(0.75f, 0.1f, 0.07f));
            Case("koli_makarna", new Color(0.93f, 0.7f, 0.14f));
            Case("koli_meyvesuyu", new Color(0.92f, 0.42f, 0.08f));
            Case("koli_konserve", new Color(0.16f, 0.45f, 0.2f));
            Case("koli_biskuvi", new Color(0.18f, 0.3f, 0.6f));
            Save("cuval", k =>
            {
                var sack = mat("CuvalBezi", new Color(0.72f, 0.6f, 0.42f), 0.05f);
                float[] ys = { 0f, 0.06f, 0.2f, 0.36f, 0.45f, 0.48f, 0.55f }, rs = { 0.13f, 0.18f, 0.2f, 0.17f, 0.08f, 0.05f, 0.09f };
                for (int i = 0; i + 1 < ys.Length; i++) k.Pipe(Vector3.up * ys[i], Vector3.up * ys[i + 1], rs[i], rs[i + 1], sack, 16);
                k.Pipe(Vector3.up * 0.465f, Vector3.up * 0.49f, 0.066f, 0.066f, m.wood, 12);
                k.Box(new Vector3(0, 0.22f, -0.19f), new Vector3(0.17f, 0.14f, 0.03f), china);
            });
            return result;
        }
    }
}
