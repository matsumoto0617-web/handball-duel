using System.Collections.Generic;
using UnityEngine;

namespace Handball
{
    /// <summary>
    /// 立方体・球・円柱・カプセル・帯状の線をまとめて1つのメッシュに組み立てる。
    /// Unity標準のプリミティブ（当たり判定つき）を使わず、描画回数も減らすため。
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        public int VertexCount => v.Count;

        public void AddBox(Vector3 c, Vector3 size, Quaternion r)
        {
            Vector3 h = size * 0.5f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 u = Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up;
                Vector3 s = Vector3.Cross(d, u);
                Vector3 fc = Vector3.Scale(d, h);
                Vector3 su = Vector3.Scale(u, h);
                Vector3 ss = Vector3.Scale(s, h);
                int b = v.Count;
                v.Add(c + r * (fc - su - ss)); v.Add(c + r * (fc + su - ss));
                v.Add(c + r * (fc + su + ss)); v.Add(c + r * (fc - su + ss));
                Vector3 nn = r * d;
                for (int i = 0; i < 4; i++) n.Add(nn);
                // 外向きになるよう向きを判定して三角形を張る
                Vector3 tri = Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]);
                if (Vector3.Dot(tri, nn) < 0) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
                else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
            }
        }

        public void AddSphere(Vector3 c, Vector3 radii, Quaternion r, int seg = 12, int rings = 8)
        {
            int b = v.Count;
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                for (int j = 0; j <= seg; j++)
                {
                    float p = 2 * Mathf.PI * j / seg;
                    Vector3 d = new Vector3(Mathf.Sin(a) * Mathf.Cos(p), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(p));
                    v.Add(c + r * Vector3.Scale(d, radii));
                    n.Add((r * new Vector3(d.x / Mathf.Max(radii.x, 1e-4f), d.y / Mathf.Max(radii.y, 1e-4f), d.z / Mathf.Max(radii.z, 1e-4f))).normalized);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a0 = b + i * (seg + 1) + j, a1 = a0 + seg + 1;
                    t.Add(a0); t.Add(a0 + 1); t.Add(a1);
                    t.Add(a0 + 1); t.Add(a1 + 1); t.Add(a1);
                }
        }

        /// <summary>p0 から p1 へ伸びる円柱（端は閉じない）。</summary>
        public void AddCylinder(Vector3 p0, Vector3 p1, float r0, float r1, int seg = 12)
        {
            Vector3 axis = p1 - p0;
            if (axis.sqrMagnitude < 1e-8f) return;
            Quaternion q = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            int b = v.Count;
            for (int j = 0; j <= seg; j++)
            {
                float p = 2 * Mathf.PI * j / seg;
                Vector3 d = new Vector3(Mathf.Cos(p), 0, Mathf.Sin(p));
                Vector3 wd = q * d;
                v.Add(p0 + wd * r0); n.Add(wd);
                v.Add(p1 + wd * r1); n.Add(wd);
            }
            for (int j = 0; j < seg; j++)
            {
                int a = b + j * 2;
                t.Add(a); t.Add(a + 1); t.Add(a + 2);
                t.Add(a + 1); t.Add(a + 3); t.Add(a + 2);
            }
        }

        public void AddCapsule(Vector3 p0, Vector3 p1, float r)
        {
            AddCylinder(p0, p1, r, r);
            AddSphere(p0, Vector3.one * r, Quaternion.identity, 10, 6);
            AddSphere(p1, Vector3.one * r, Quaternion.identity, 10, 6);
        }

        /// <summary>床に貼る帯（折れ線）。y は少し浮かせて置く。</summary>
        public void AddFloorStrip(IList<Vector3> pts, float width, float y)
        {
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i], c = pts[i + 1];
                Vector3 dir = c - a; dir.y = 0;
                if (dir.sqrMagnitude < 1e-8f) continue;
                Vector3 side = Vector3.Cross(Vector3.up, dir.normalized) * (width * 0.5f);
                int b = v.Count;
                v.Add(new Vector3(a.x, y, a.z) - side); v.Add(new Vector3(a.x, y, a.z) + side);
                v.Add(new Vector3(c.x, y, c.z) + side); v.Add(new Vector3(c.x, y, c.z) - side);
                for (int k = 0; k < 4; k++) n.Add(Vector3.up);
                AddUpQuad(b);
            }
        }

        public void AddFloorQuad(float x0, float z0, float x1, float z1, float y)
        {
            int b = v.Count;
            v.Add(new Vector3(x0, y, z0)); v.Add(new Vector3(x0, y, z1));
            v.Add(new Vector3(x1, y, z1)); v.Add(new Vector3(x1, y, z0));
            for (int k = 0; k < 4; k++) n.Add(Vector3.up);
            AddUpQuad(b);
        }

        /// <summary>扇形の床面（ゴールエリアなど）。</summary>
        public void AddFloorPolygon(IList<Vector3> outline, float y)
        {
            // 重心から扇状に張る（凸に近い形のみ想定）
            Vector3 c = Vector3.zero;
            foreach (var p in outline) c += p;
            c /= outline.Count;
            int b = v.Count;
            v.Add(new Vector3(c.x, y, c.z)); n.Add(Vector3.up);
            foreach (var p in outline) { v.Add(new Vector3(p.x, y, p.z)); n.Add(Vector3.up); }
            for (int i = 0; i < outline.Count; i++)
            {
                int i0 = b + 1 + i, i1 = b + 1 + (i + 1) % outline.Count;
                Vector3 cr = Vector3.Cross(v[i0] - v[b], v[i1] - v[b]);
                if (cr.y > 0) { t.Add(b); t.Add(i0); t.Add(i1); } else { t.Add(b); t.Add(i1); t.Add(i0); }
            }
        }

        void AddUpQuad(int b)
        {
            Vector3 cr = Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]);
            if (cr.y > 0) { t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3); }
            else { t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2); }
        }

        public Mesh ToMesh(string name = "Built")
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class Mats
    {
        static Material _base;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        static Material Base
        {
            get
            {
                if (_base != null) return _base;
                // ビルド時に Editor/EnsureAssets.cs が Resources/Materials/Lit.mat を作る
                _base = Resources.Load<Material>("Materials/Lit");
                if (_base == null) _base = new Material(Shader.Find("Standard"));
                return _base;
            }
        }

        public static Material Get(Color c, float smooth = 0.25f)
        {
            if (cache.TryGetValue(c, out var m)) return m;
            m = new Material(Base) { color = c };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth * 0.4f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            cache[c] = m;
            return m;
        }

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }

    public static class Spawn
    {
        public static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }
    }
}
