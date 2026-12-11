using System.Collections.Generic;
using UnityEngine;

namespace Handball
{
    /// <summary>
    /// 体育館とコート（ゴール側の半面）を組み立てる。
    /// 座標系：ゴールライン上が z=0、ゴール中央が x=0、コート側が +z。単位は m。
    /// </summary>
    public static class Arena
    {
        public const float CourtHalfWidth = 10f;   // コート幅 20m
        public const float CenterLineZ = 20f;      // 40m コートの半分

        static readonly Color Court = Mats.Hex("#2f6db0");
        static readonly Color Area = Mats.Hex("#df7a2c");
        static readonly Color Wood = Mats.Hex("#c48e5a");
        static readonly Color Line = Mats.Hex("#f4f4f0");
        static readonly Color Wall = Mats.Hex("#d9dbe0");
        static readonly Color WallLow = Mats.Hex("#2b3446");

        public static void Build(Transform root)
        {
            var t = Tuning.Current;
            BuildFloor(root);
            BuildLines(root);
            BuildGoal(root, t);
            BuildHall(root);
            BuildLights();
        }

        static void BuildFloor(Transform root)
        {
            var wood = new MeshBuilder();
            wood.AddFloorQuad(-30, -12, 30, 40, 0f);
            Spawn.MeshObject("Floor", wood.ToMesh(), Mats.Get(Wood, 0.45f), root, false);

            var court = new MeshBuilder();
            court.AddFloorQuad(-CourtHalfWidth, 0, CourtHalfWidth, CenterLineZ + 20, 0.001f);
            Spawn.MeshObject("Court", court.ToMesh(), Mats.Get(Court, 0.4f), root, false);

            var area = new MeshBuilder();
            area.AddFloorPolygon(AreaOutline(6f, true), 0.002f);
            Spawn.MeshObject("GoalArea", area.ToMesh(), Mats.Get(Area, 0.4f), root, false);
        }

        /// <summary>ゴールポストを中心とした半径 r の弧＋直線（6m・9mライン）。</summary>
        public static List<Vector3> AreaOutline(float r, bool closeOnGoalLine)
        {
            var pts = new List<Vector3>();
            float post = Tuning.Current.goalHalfWidth;
            // 左側の弧：中心 (-post,0)、角度は +x 方向から測る
            for (int i = 0; i <= 24; i++)
            {
                float a = Mathf.Lerp(180f, 90f, i / 24f) * Mathf.Deg2Rad;
                var p = new Vector3(-post + Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (p.x >= -CourtHalfWidth) pts.Add(p);
            }
            for (int i = 0; i <= 24; i++)
            {
                float a = Mathf.Lerp(90f, 0f, i / 24f) * Mathf.Deg2Rad;
                var p = new Vector3(post + Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (p.x <= CourtHalfWidth) pts.Add(p);
            }
            if (closeOnGoalLine)
            {
                pts.Insert(0, new Vector3(-post - r, 0, 0));
                pts.Add(new Vector3(post + r, 0, 0));
            }
            return pts;
        }

        static void BuildLines(Transform root)
        {
            const float w = 0.05f, y = 0.004f;
            var mb = new MeshBuilder();
            // 外枠・ゴールライン・センターライン
            mb.AddFloorStrip(new[] { new Vector3(-CourtHalfWidth, 0, CenterLineZ + 20), new Vector3(-CourtHalfWidth, 0, 0),
                                     new Vector3(CourtHalfWidth, 0, 0), new Vector3(CourtHalfWidth, 0, CenterLineZ + 20) }, w, y);
            mb.AddFloorStrip(new[] { new Vector3(-CourtHalfWidth, 0, CenterLineZ), new Vector3(CourtHalfWidth, 0, CenterLineZ) }, w, y);
            // 6m ライン
            mb.AddFloorStrip(AreaOutline(6f, false), w, y);
            // 9m フリースローライン（破線）
            var nine = AreaOutline(9f, false);
            for (int i = 0; i < nine.Count - 1; i += 2)
                mb.AddFloorStrip(new[] { nine[i], nine[i + 1] }, w, y);
            // 7m ライン（長さ1m）と 4m の GK 制限ライン（15cm）
            mb.AddFloorStrip(new[] { new Vector3(-0.5f, 0, 7f), new Vector3(0.5f, 0, 7f) }, w, y);
            mb.AddFloorStrip(new[] { new Vector3(-0.075f, 0, 4f), new Vector3(0.075f, 0, 4f) }, w, y);
            Spawn.MeshObject("Lines", mb.ToMesh(), Mats.Get(Line, 0.3f), root, false);
        }

        static void BuildGoal(Transform root, Tuning t)
        {
            float hw = t.goalHalfWidth, h = t.goalHeight, pw = t.postWidth;
            // 赤白の縞（20cm ごと）
            var red = new MeshBuilder();
            var white = new MeshBuilder();
            void Striped(Vector3 a, Vector3 b, Vector3 thick)
            {
                float len = Vector3.Distance(a, b);
                int nSeg = Mathf.Max(1, Mathf.RoundToInt(len / 0.2f));
                Vector3 dir = (b - a) / nSeg;
                for (int i = 0; i < nSeg; i++)
                {
                    Vector3 c = a + dir * (i + 0.5f);
                    Vector3 size = new Vector3(
                        Mathf.Abs(dir.x) > 0 ? Mathf.Abs(dir.x) : thick.x,
                        Mathf.Abs(dir.y) > 0 ? Mathf.Abs(dir.y) : thick.y,
                        thick.z);
                    (i % 2 == 0 ? red : white).AddBox(c, size, Quaternion.identity);
                }
            }
            var th = new Vector3(pw, pw, pw);
            Striped(new Vector3(-hw - pw / 2, 0, -pw / 2), new Vector3(-hw - pw / 2, h + pw, -pw / 2), th);
            Striped(new Vector3(hw + pw / 2, 0, -pw / 2), new Vector3(hw + pw / 2, h + pw, -pw / 2), th);
            Striped(new Vector3(-hw - pw, h + pw / 2, -pw / 2), new Vector3(hw + pw, h + pw / 2, -pw / 2), th);
            Spawn.MeshObject("GoalRed", red.ToMesh(), Mats.Get(Mats.Hex("#d42a2a"), 0.6f), root);
            Spawn.MeshObject("GoalWhite", white.ToMesh(), Mats.Get(Mats.Hex("#f6f6f6"), 0.6f), root);

            // ネット：細い棒を格子状に並べる（奥行き 下1.0m・上0.8m）
            var net = new MeshBuilder();
            const float s = 0.1f, d = 0.012f;
            float dTop = 0.8f, dBot = 1.0f;
            // 背面
            for (float x = -hw; x <= hw + 1e-3f; x += s)
                net.AddCylinder(new Vector3(x, 0, -dBot), new Vector3(x, h, -dTop), d, d, 4);
            for (float y = 0; y <= h + 1e-3f; y += s)
            {
                float z = -Mathf.Lerp(dBot, dTop, y / h);
                net.AddCylinder(new Vector3(-hw, y, z), new Vector3(hw, y, z), d, d, 4);
            }
            // 天井と側面
            for (float x = -hw; x <= hw + 1e-3f; x += s)
                net.AddCylinder(new Vector3(x, h, 0), new Vector3(x, h, -dTop), d, d, 4);
            for (float z = 0; z <= dTop + 1e-3f; z += s)
                net.AddCylinder(new Vector3(-hw, h, -z), new Vector3(hw, h, -z), d, d, 4);
            foreach (float sx in new[] { -hw, hw })
            {
                for (float y = 0; y <= h + 1e-3f; y += s)
                    net.AddCylinder(new Vector3(sx, y, 0), new Vector3(sx, y, -Mathf.Lerp(dBot, dTop, y / h)), d, d, 4);
                for (float z = 0; z <= dBot + 1e-3f; z += s)
                    net.AddCylinder(new Vector3(sx, 0, -z), new Vector3(sx, h, -Mathf.Min(z, dTop)), d, d, 4);
            }
            Spawn.MeshObject("Net", net.ToMesh(), Mats.Get(Mats.Hex("#eeeeee"), 0.1f), root, false);
        }

        static void BuildHall(Transform root)
        {
            // ゴール裏の壁と広告ボード、サイドの観客席
            var wall = new MeshBuilder();
            wall.AddBox(new Vector3(0, 6, -5.5f), new Vector3(60, 12, 0.4f), Quaternion.identity);
            wall.AddBox(new Vector3(-16, 6, 15), new Vector3(0.4f, 12, 60), Quaternion.identity);
            wall.AddBox(new Vector3(16, 6, 15), new Vector3(0.4f, 12, 60), Quaternion.identity);
            Spawn.MeshObject("Walls", wall.ToMesh(), Mats.Get(Wall, 0.2f), root, false);

            var low = new MeshBuilder();
            low.AddBox(new Vector3(0, 1.1f, -5.2f), new Vector3(60, 2.2f, 0.3f), Quaternion.identity);
            Spawn.MeshObject("WallLow", low.ToMesh(), Mats.Get(WallLow, 0.2f), root, false);

            string[] boardCols = { "#1f4fb4", "#f2f2f2", "#d42a2a", "#1d1d1d", "#f0b323", "#1f4fb4" };
            for (int i = 0; i < boardCols.Length; i++)
            {
                var b = new MeshBuilder();
                b.AddBox(new Vector3(-12.5f + i * 5f, 0.45f, -3.2f), new Vector3(4.8f, 0.9f, 0.12f), Quaternion.identity);
                Spawn.MeshObject("Board" + i, b.ToMesh(), Mats.Get(Mats.Hex(boardCols[i]), 0.5f), root, false);
            }

            // ひな壇と観客（色ごとにメッシュをまとめる）
            var stand = new MeshBuilder();
            string[] crowdCols = { "#1f4fb4", "#e8e8e8", "#2a2a2a", "#d42a2a", "#5a6b7c", "#e2b07a" };
            var crowd = new MeshBuilder[crowdCols.Length];
            for (int i = 0; i < crowd.Length; i++) crowd[i] = new MeshBuilder();
            var rnd = new System.Random(7);
            foreach (float side in new[] { -1f, 1f })
            {
                for (int row = 0; row < 6; row++)
                {
                    float x = side * (12.5f + row * 0.85f);
                    float y = 0.45f + row * 0.45f;
                    stand.AddBox(new Vector3(x, y * 0.5f, 12), new Vector3(0.85f, y, 34), Quaternion.identity);
                    for (float z = -3f; z < 28f; z += 0.62f)
                    {
                        if (rnd.NextDouble() < 0.3) continue;
                        int c = rnd.Next(crowdCols.Length);
                        float jitter = (float)rnd.NextDouble() * 0.2f;
                        crowd[c].AddBox(new Vector3(x, y + 0.35f, z + jitter), new Vector3(0.38f, 0.7f, 0.42f), Quaternion.identity);
                        crowd[(c + 5) % crowdCols.Length].AddSphere(new Vector3(x, y + 0.85f, z + jitter), Vector3.one * 0.13f, Quaternion.identity, 6, 4);
                    }
                }
            }
            Spawn.MeshObject("Stands", stand.ToMesh(), Mats.Get(Mats.Hex("#3b4356"), 0.2f), root, false);
            for (int i = 0; i < crowd.Length; i++)
                Spawn.MeshObject("Crowd" + i, crowd[i].ToMesh(), Mats.Get(Mats.Hex(crowdCols[i]), 0.2f), root, false);
        }

        static void BuildLights()
        {
            var sun = new GameObject("Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.95f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = 0.55f;
            sun.transform.rotation = Quaternion.Euler(62f, -24f, 0f);
            // 空の映り込みで白っぽくならないよう、反射を弱める
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.12f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
            QualitySettings.shadowDistance = 22f;
            QualitySettings.shadowResolution = ShadowResolution.Medium;
            QualitySettings.shadowCascades = 1;
        }
    }
}
