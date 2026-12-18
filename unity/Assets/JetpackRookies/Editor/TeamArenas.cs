#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetpackRookies.EditorTools
{
    /// The three team arenas (Blue base on the left, Red base on the right), built from simple shapes in a chunky toy style:
    ///   LavaKeep      - floating volcanic keep, skull mountain with a lavafall, purple crystals, dead trees, lava sea below
    ///   JungleOutpost - concrete outpost on jungle cliffs, shipping containers, holo beacon, HQ with radar dish, waterfalls, ocean
    ///   FrostFort     - snowy fortress, ice crystal shrine, frozen waterfall arch, pines, icy sea with floes
    /// Shared layout: round plaza on a floating cliff, raised team bases with glowing gates, crown banners and spawn pads,
    /// a central objective, two watchtowers at the back, a bridge at the front to a jump-pad island.
    public static partial class ArenaBuilder
    {
        class Theme
        {
            public string id;
            public Color stone, stoneDark, floor, floorLine, rock, rock2, cap, accent, wood, below, fog, skyTint, skyGround, sun, ambSky, ambEq, ambGround;
            public float belowGlow, skyExposure = 1.3f, atmosphere = .8f, sunIntensity = 1.5f, fogStart = 60, fogEnd = 230;
            public Vector3 sunRot = new Vector3(45, -30, 0);
            public bool snow, lava, jungle;

            public static Theme Get(string id)
            {
                switch (id)
                {
                    case "LavaKeep":
                        return new Theme
                        {
                            id = id, lava = true,
                            stone = new Color(.42f, .38f, .45f), stoneDark = new Color(.27f, .24f, .3f), floor = new Color(.5f, .46f, .52f), floorLine = new Color(.3f, .27f, .33f),
                            rock = new Color(.36f, .3f, .34f), rock2 = new Color(.26f, .22f, .26f), accent = new Color(1f, .45f, .1f), wood = new Color(.55f, .37f, .22f),
                            below = new Color(1f, .35f, .05f), belowGlow = 2.2f, fog = new Color(.95f, .55f, .4f), skyTint = new Color(.75f, .4f, .6f), skyGround = new Color(.9f, .45f, .3f),
                            skyExposure = 1.1f, atmosphere = 1.6f, sun = new Color(1f, .75f, .55f), sunIntensity = 1.35f, sunRot = new Vector3(30, -40, 0),
                            ambSky = new Color(.65f, .5f, .7f), ambEq = new Color(.75f, .5f, .45f), ambGround = new Color(.6f, .3f, .15f), fogStart = 55, fogEnd = 200
                        };
                    case "JungleOutpost":
                        return new Theme
                        {
                            id = id, jungle = true,
                            stone = new Color(.68f, .68f, .66f), stoneDark = new Color(.45f, .46f, .47f), floor = new Color(.62f, .63f, .63f), floorLine = new Color(.48f, .5f, .52f),
                            rock = new Color(.6f, .58f, .55f), rock2 = new Color(.48f, .46f, .44f), accent = new Color(.25f, .85f, 1f), wood = new Color(.55f, .4f, .25f),
                            below = new Color(.15f, .55f, .75f), belowGlow = 0, fog = new Color(.72f, .86f, .95f), skyTint = new Color(.45f, .7f, 1f), skyGround = new Color(.6f, .8f, .9f),
                            skyExposure = 1.4f, atmosphere = .7f, sun = new Color(1f, .95f, .82f), sunIntensity = 1.7f, sunRot = new Vector3(50, -25, 0),
                            ambSky = new Color(.6f, .78f, 1f), ambEq = new Color(.7f, .78f, .72f), ambGround = new Color(.4f, .45f, .35f), fogStart = 80, fogEnd = 280
                        };
                    default: // FrostFort
                        return new Theme
                        {
                            id = "FrostFort", snow = true,
                            stone = new Color(.42f, .46f, .62f), stoneDark = new Color(.3f, .33f, .48f), floor = new Color(.78f, .84f, .95f), floorLine = new Color(.6f, .68f, .85f),
                            rock = new Color(.4f, .44f, .6f), rock2 = new Color(.3f, .34f, .5f), cap = new Color(.95f, .97f, 1f), accent = new Color(.35f, .85f, 1f), wood = new Color(.55f, .38f, .24f),
                            below = new Color(.25f, .65f, .95f), belowGlow = .25f, fog = new Color(.7f, .82f, 1f), skyTint = new Color(.3f, .5f, 1f), skyGround = new Color(.55f, .75f, 1f),
                            skyExposure = 1.2f, atmosphere = .9f, sun = new Color(.85f, .92f, 1f), sunIntensity = 1.45f, sunRot = new Vector3(40, -35, 0),
                            ambSky = new Color(.6f, .75f, 1f), ambEq = new Color(.65f, .75f, .95f), ambGround = new Color(.5f, .6f, .8f), fogStart = 60, fogEnd = 230
                        };
                }
            }
        }

        static readonly Color BLUE = new Color(.2f, .5f, 1f), RED = new Color(1f, .22f, .2f);
        static Theme T;
        static Transform A;   // arena root

        // ---------- small shape helpers ----------
        static Material Glow(string name, Color c, float intensity)
        {
            var m = M(name, c, .6f);
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(m); return m;
        }
        static Material TM(string n, Color c, float smooth = .2f) => M(T.id + "_" + n, c, smooth);
        static Material TG(string n, Color c, float k) => Glow(T.id + "_" + n, c, k);

        static GameObject Shape(PrimitiveType t, string n, Vector3 pos, Vector3 size, Material m, Vector3 rot = default, bool collide = true, Transform parent = null)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; g.transform.SetParent(parent ? parent : A, false);
            g.transform.localPosition = pos; g.transform.localScale = size; g.transform.localRotation = Quaternion.Euler(rot);
            g.GetComponent<Renderer>().sharedMaterial = m; g.isStatic = true;
            if (!collide) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }
        static GameObject Cube(string n, Vector3 pos, Vector3 size, Material m, float yaw = 0, bool collide = true, Transform p = null) => Shape(PrimitiveType.Cube, n, pos, size, m, new Vector3(0, yaw, 0), collide, p);
        /// Cylinder by real height: pos = centre.
        static GameObject Cyl(string n, Vector3 pos, float diameter, float height, Material m, bool collide = true, Transform p = null) => Shape(PrimitiveType.Cylinder, n, pos, new Vector3(diameter, height / 2, diameter), m, default, collide, p);
        static GameObject Ball(string n, Vector3 pos, Vector3 size, Material m, bool collide = false, Transform p = null) => Shape(PrimitiveType.Sphere, n, pos, size, m, default, collide, p);
        static void PointLight(Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(A, false); l.transform.localPosition = pos;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        }
        static Transform AddSpawn(List<Transform> all, Vector3 v, List<Transform> team = null)
        {
            var t = new GameObject("Spawn" + all.Count).transform; t.SetParent(A); t.position = v + Vector3.up * .15f; all.Add(t); team?.Add(t); return t;
        }
        static void SnowCap(GameObject g, float extra = .12f)
        {
            if (!T.snow || !g) return;
            var b = g.GetComponent<Renderer>().bounds;
            Cube("Snow", new Vector3(b.center.x, b.max.y + .08f, b.center.z), new Vector3(b.size.x + extra, .22f, b.size.z + extra), TM("Snow", T.cap, .5f), 0, false);
        }

        // ---------- the arena ----------
        static List<Transform> TeamArena(Theme theme)
        {
            T = theme; Random.InitState(theme.id.GetHashCode());
            A = new GameObject("Arena").transform;
            var spawns = new List<Transform>();

            // lighting, sky, fog for the theme
            sun.color = T.sun; sun.intensity = T.sunIntensity; sun.transform.rotation = Quaternion.Euler(T.sunRot);
            RenderSettings.ambientSkyColor = T.ambSky; RenderSettings.ambientEquatorColor = T.ambEq; RenderSettings.ambientGroundColor = T.ambGround;
            RenderSettings.fogColor = T.fog; RenderSettings.fogStartDistance = T.fogStart; RenderSettings.fogEndDistance = T.fogEnd;
            RenderSettings.skybox = SkyMaterial(T.id + "Sky", T.skyTint, T.skyGround, T.skyExposure, T.atmosphere);

            Material stone = TM("Stone", T.stone, .25f), stoneD = TM("StoneDark", T.stoneDark, .2f), floor = TM("Floor", T.floor, .3f), line = TM("FloorLine", T.floorLine, .2f),
                rock = TM("Rock", T.rock, .1f), rock2 = TM("Rock2", T.rock2, .1f), wood = TM("Wood", T.wood, .15f), woodD = TM("WoodDark", T.wood * .7f, .1f),
                metal = TM("Metal", new Color(.28f, .3f, .34f), .6f), accent = TG("Accent", T.accent, 2.5f);

            Plaza(stone, stoneD, floor, line, rock, rock2, accent);
            for (int side = -1; side <= 1; side += 2) Base(side, spawns, stone, stoneD, wood, woodD, metal, rock, rock2);
            Centre(stone, stoneD, rock2, accent, spawns);
            for (int side = -1; side <= 1; side += 2) Tower(new Vector3(side * 13, 0, 17), side, wood, woodD, stone);
            BackPiece(stone, stoneD, rock, rock2, metal, accent);
            FrontBridge(wood, woodD, stone, rock, rock2, spawns);
            Cover(wood, woodD, stone, stoneD, metal);
            Decor(rock, rock2, wood);
            Below();
            return spawns;
        }

        static void Plaza(Material stone, Material stoneD, Material floor, Material line, Material rock, Material rock2, Material accent)
        {
            // floating round plaza: walk surface at y = 0
            Cyl("Plaza", new Vector3(0, -1.5f, 0), 46, 3, stone);
            Cyl("PlazaFloor", new Vector3(0, .02f, 0), 44.6f, .06f, floor, false);
            for (int k = -5; k <= 5; k++)   // tile grid
            {
                float x = k * 4f, half = Mathf.Sqrt(Mathf.Max(0, 22.2f * 22.2f - x * x));
                Cube("TileLine", new Vector3(x, .06f, 0), new Vector3(.12f, .02f, half * 2), line, 0, false);
                Cube("TileLine", new Vector3(0, .06f, x), new Vector3(half * 2, .02f, .12f), line, 0, false);
            }
            if (T.lava) for (int k = 0; k < 12; k++)   // glowing lava cracks between tiles
                {
                    float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(6f, 20f);
                    Cube("LavaCrack", new Vector3(Mathf.Cos(a) * r, .07f, Mathf.Sin(a) * r), new Vector3(Random.Range(1.5f, 4f), .02f, .14f), TG("Crack", T.accent, 3f), Random.Range(0, 180f), false);
                }
            // chunky cliff under the plaza
            Cyl("CliffA", new Vector3(0, -6, 0), 42, 7, rock); Cyl("CliffB", new Vector3(0, -12.5f, 0), 32, 7, rock2); Cyl("CliffC", new Vector3(0, -18.5f, 0), 18, 6, rock2, false);
            for (int i = 0; i < 28; i++)
            {
                float a = i / 28f * Mathf.PI * 2, r = Random.Range(20f, 22.5f), h = Random.Range(3f, 7f);
                Shape(PrimitiveType.Cube, "CliffChunk", new Vector3(Mathf.Cos(a) * r, -2.5f - h / 2, Mathf.Sin(a) * r), new Vector3(Random.Range(3f, 5.5f), h, Random.Range(3f, 5f)),
                    i % 2 == 0 ? rock : rock2, new Vector3(Random.Range(-8f, 8f), -a * Mathf.Rad2Deg + Random.Range(-15f, 15f), Random.Range(-8f, 8f)), false);
                if (T.snow && i % 2 == 0)   // icicles
                    Shape(PrimitiveType.Cube, "Icicle", new Vector3(Mathf.Cos(a) * (r + .8f), -3.2f, Mathf.Sin(a) * (r + .8f)), new Vector3(.5f, 2.6f, .5f), TG("Ice", T.accent, .6f), new Vector3(0, a * 57f, 45), false);
            }
            if (T.lava || T.jungle)   // falls pouring off the edge
                foreach (float deg in new[] { 135f, 200f, 340f, 45f })
                {
                    float a = deg * Mathf.Deg2Rad;
                    var m = T.lava ? TG("LavaFall", T.accent, 3.5f) : TG("Water", new Color(.55f, .85f, 1f), .5f);
                    Cube("Fall", new Vector3(Mathf.Cos(a) * 22.6f, -14f, Mathf.Sin(a) * 22.6f), new Vector3(2.2f, 28f, .6f), m, -deg + 90, false);
                }
            // low rim walls with gaps (bases left/right, bridge at the front)
            for (int i = 0; i < 20; i++)
            {
                float deg = i * 18 + 9; float a = deg * Mathf.Deg2Rad;
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 0)) < 30 || Mathf.Abs(Mathf.DeltaAngle(deg, 180)) < 30 || Mathf.Abs(Mathf.DeltaAngle(deg, 270)) < 14) continue;
                var w = Cube("RimWall", new Vector3(Mathf.Cos(a) * 21.6f, .45f, Mathf.Sin(a) * 21.6f), new Vector3(.8f, .9f, 4.6f), stoneD, -deg);
                SnowCap(w);
            }
        }

        static void Base(int side, List<Transform> spawns, Material stone, Material stoneD, Material wood, Material woodD, Material metal, Material rock, Material rock2)
        {
            Color team = side < 0 ? BLUE : RED; string tn = side < 0 ? "Blue" : "Red";
            var teamGlow = Glow("Team" + tn + "Glow", team, 3f); var teamFlat = M("Team" + tn, team, .3f);
            var list = side < 0 ? blueSpawns : redSpawns;
            float cx = side * 31;
            // raised base platform (top y = 2) on its own cliff, touching the plaza
            Cube("BasePlatform", new Vector3(cx, -.5f, 0), new Vector3(18, 5, 20), stone);
            Cube("BaseFloor", new Vector3(cx, 2.03f, 0), new Vector3(17.6f, .06f, 19.6f), TM("Floor", T.floor, .3f), 0, false);
            Cube("BaseCliff", new Vector3(cx, -6.5f, 0), new Vector3(15, 8, 17), rock2);
            Shape(PrimitiveType.Cube, "BaseCliffTip", new Vector3(cx, -12, 0), new Vector3(9, 6, 10), rock2, new Vector3(0, 20, 8), false);
            // stairs down to the plaza, front and back
            foreach (float z in new[] { -6.5f, 6.5f })
                for (int k = 0; k < 5; k++)
                {
                    float x = side * (17.4f + k * 1.0f);
                    Cube("Step", new Vector3(x, .2f + k * .4f - .2f, z), new Vector3(1.05f, .4f + k * .4f, 4.6f), wood);
                    if (k == 4) { Cube("Rail", new Vector3(side * 19.4f, 1.5f, z - 2.4f), new Vector3(5, .15f, .15f), woodD, 0, false); Cube("Rail", new Vector3(side * 19.4f, 1.5f, z + 2.4f), new Vector3(5, .15f, .15f), woodD, 0, false); }
                }
            // edge walls of the base (gaps for the stairs)
            foreach (float z in new[] { -9.6f, 9.6f }) SnowCap(Cube("BaseWall", new Vector3(cx, 2.55f, z), new Vector3(17, 1.1f, .8f), stoneD));
            SnowCap(Cube("BaseWall", new Vector3(side * 39.6f, 2.55f, 0), new Vector3(.8f, 1.1f, 19), stoneD));
            SnowCap(Cube("BaseWall", new Vector3(side * 22.4f, 2.55f, 0), new Vector3(.8f, 1.1f, 7), stoneD));

            // gatehouse: walls around a glowing gate that faces the centre
            float gx = side * 34.5f, inner = side * 31.2f; float y0 = 2;
            Cube("HouseBack", new Vector3(side * 37.6f, y0 + 3.4f, 0), new Vector3(1.2f, 6.8f, 10), stoneD);
            foreach (float z in new[] { -3.7f, 3.7f }) Cube("HousePillar", new Vector3(gx, y0 + 3.4f, z), new Vector3(7.4f, 6.8f, 2.6f), stone);
            Cube("HouseLintel", new Vector3(gx, y0 + 5.6f, 0), new Vector3(7.4f, 2.4f, 4.8f), stone);
            Cube("GateDark", new Vector3(side * 36.6f, y0 + 2.2f, 0), new Vector3(.4f, 4.4f, 4.8f), M("GateDark", new Color(.04f, .05f, .08f)), 0, false);
            // glowing frame + inner glow
            Cube("GateFrameL", new Vector3(inner, y0 + 2.2f, -2.45f), new Vector3(.25f, 4.4f, .2f), teamGlow, 0, false);
            Cube("GateFrameR", new Vector3(inner, y0 + 2.2f, 2.45f), new Vector3(.25f, 4.4f, .2f), teamGlow, 0, false);
            Cube("GateFrameT", new Vector3(inner, y0 + 4.42f, 0), new Vector3(.25f, .2f, 5.1f), teamGlow, 0, false);
            Cube("GatePortal", new Vector3(side * 36.3f, y0 + 2.2f, 0), new Vector3(.1f, 4.2f, 4.6f), Glow("Team" + tn + "Portal", team * .6f, 1.2f), 0, false);
            // neon strip + roof with merlons + beacon light
            Cube("Neon", new Vector3(inner, y0 + 6.2f, 0), new Vector3(.2f, .18f, 9.6f), teamGlow, 0, false);
            Cube("Roof", new Vector3(gx, y0 + 7.0f, 0), new Vector3(8.2f, .6f, 10.6f), stoneD);
            for (int k = -2; k <= 2; k++) SnowCap(Cube("Merlon", new Vector3(inner, y0 + 7.8f, k * 2.4f), new Vector3(.9f, 1f, 1.1f), stone, 0, false));
            Cube("Beacon", new Vector3(gx, y0 + 7.8f, 0), new Vector3(1.1f, 1f, 1.1f), teamGlow, 0, false);
            PointLight(new Vector3(gx, y0 + 9, 0), team, 6, 16);
            SnowCap(Cube("RoofSnowBase", new Vector3(gx, y0 + 7.31f, 0), new Vector3(8.2f, .02f, 10.6f), stoneD, 0, false), .3f);
            // crown banner on the gate side
            var banner = Cube("Banner", new Vector3(inner - side * .1f, y0 + 4.2f, side * -5.6f), new Vector3(.15f, 3.2f, 2f), teamFlat, 0, false);
            var white = M("BannerWhite", new Color(.97f, .97f, .97f));
            float bz = side * -5.6f, bx = inner - side * .25f;
            Cube("CrownBar", new Vector3(bx, y0 + 4.0f, bz), new Vector3(.06f, .25f, 1.1f), white, 0, false);
            for (int k = -1; k <= 1; k++) Cube("CrownSpike", new Vector3(bx, y0 + 4.4f + (k == 0 ? .1f : 0), bz + k * .45f), new Vector3(.06f, .55f, .22f), white, 0, false);
            Cube("BannerPole", new Vector3(bx, y0 + 5.9f, bz), new Vector3(.12f, .12f, 2.4f), metal, 0, false);
            // lanterns either side of the gate
            foreach (float z in new[] { -3.2f, 3.2f }) { Cube("Lantern", new Vector3(inner - side * .3f, y0 + 3.5f, z), new Vector3(.45f, .6f, .45f), TG("Lantern", new Color(1f, .75f, .35f), 3f), 0, false); }

            // spawn pad: glowing team disc with a star
            var pad = new Vector3(side * 26.5f, y0, -1.5f);
            Cyl("SpawnPad", pad + Vector3.up * .06f, 6.4f, .1f, Glow("Team" + tn + "Pad", team * .55f, 1.4f), false);
            Cyl("SpawnPadRing", pad + Vector3.up * .09f, 5.2f, .1f, teamFlat, false);
            Cyl("SpawnPadInner", pad + Vector3.up * .12f, 4.6f, .1f, Glow("Team" + tn + "Pad", team * .55f, 1.4f), false);
            for (int k = 0; k < 5; k++) Cube("StarRay", pad + new Vector3(0, .16f, 0) + Quaternion.Euler(0, k * 72, 0) * Vector3.forward * .7f, new Vector3(.5f, .04f, 1.4f), white, k * 72, false);
            for (int k = 0; k < 4; k++) AddSpawn(spawns, pad + Quaternion.Euler(0, k * 90 + 45, 0) * Vector3.forward * 1.6f, list);
            AddSpawn(spawns, new Vector3(side * 33, y0, -7), list); AddSpawn(spawns, new Vector3(side * 33, y0, 7), list);

            // a few crates and barrels on the base
            Crate(new Vector3(side * 24.5f, y0, 6.5f), 1.6f, wood, woodD, 15); Crate(new Vector3(side * 25.6f, y0, 7.6f), 1.2f, wood, woodD, -10);
            Barrel(new Vector3(side * 24, y0, -7.8f), side < 0 ? BLUE : RED, metal);
        }

        static void Crate(Vector3 basePos, float size, Material wood, Material woodD, float yaw = 0)
        {
            var c = Cube("Crate", basePos + Vector3.up * size / 2, Vector3.one * size, wood, yaw);
            var p = c.transform;
            Cube("Strap", new Vector3(0, 0, .505f), new Vector3(1.02f, .16f, .02f), woodD, 0, false, p).transform.localRotation = Quaternion.Euler(0, 0, 45);
            Cube("Strap", new Vector3(0, 0, -.505f), new Vector3(1.02f, .16f, .02f), woodD, 0, false, p).transform.localRotation = Quaternion.Euler(0, 0, -45);
            Cube("Strap", new Vector3(.505f, 0, 0), new Vector3(.02f, .16f, 1.02f), woodD, 0, false, p).transform.localRotation = Quaternion.Euler(45, 0, 0);
            Cube("Strap", new Vector3(-.505f, 0, 0), new Vector3(.02f, .16f, 1.02f), woodD, 0, false, p).transform.localRotation = Quaternion.Euler(-45, 0, 0);
            Cube("Edge", new Vector3(0, .5f, 0), new Vector3(1.04f, .08f, 1.04f), woodD, 0, false, p);
            SnowCap(c, .05f);
        }

        static void Barrel(Vector3 basePos, Color band, Material metal)
        {
            var b = Cyl("Barrel", basePos + Vector3.up * .75f, 1.1f, 1.5f, M("Barrel", new Color(.25f, .27f, .32f), .5f));
            Cyl("BarrelBand", basePos + Vector3.up * .5f, 1.15f, .14f, Glow("BarrelGlow" + (band.b > band.r ? "B" : "R"), band, 2f), false);
            Cyl("BarrelBand", basePos + Vector3.up * 1.1f, 1.15f, .14f, metal, false);
            SnowCap(b, .05f);
        }

        static void Centre(Material stone, Material stoneD, Material rock2, Material accent, List<Transform> spawns)
        {
            Cyl("CentrePlatform", new Vector3(0, .6f, 0), 11, 1.2f, stone);
            Cyl("CentreGlowRing", new Vector3(0, .2f, 0), 11.6f, .3f, accent, false);
            for (int k = 0; k < 4; k++) Cube("CentreStep", Quaternion.Euler(0, k * 90 + 45, 0) * new Vector3(0, .3f, 6.1f), new Vector3(2.4f, .6f, 1.4f), stoneD, k * 90 + 45);
            if (T.lava)
            {
                for (int k = 0; k < 9; k++)
                    Shape(PrimitiveType.Cube, "Spike", new Vector3(Mathf.Cos(k * .7f) * 1.6f, 2.2f + (k % 3) * .3f, Mathf.Sin(k * .7f) * 1.6f), new Vector3(1.1f, 2.6f + k % 3, 1.1f), rock2, new Vector3(Random.Range(-15, 15), k * 40, Random.Range(-15, 15)), true);
                Ball("LavaCore", new Vector3(0, 2.4f, 0), new Vector3(2.4f, 1.2f, 2.4f), TG("LavaCore", T.accent, 4f));
                PointLight(new Vector3(0, 4, 0), T.accent, 8, 14);
            }
            else if (T.jungle)
            {
                Cyl("BeaconBase", new Vector3(0, 1.35f, 0), 4.2f, .3f, stoneD);
                Cyl("BeaconRing", new Vector3(0, 1.55f, 0), 3.6f, .1f, accent, false);
                var holo = Shape(PrimitiveType.Cube, "Holo", new Vector3(0, 3.6f, 0), new Vector3(1.2f, 1.2f, 1.2f), TG("Holo", T.accent, 3f), new Vector3(45, 0, 45), false);
                var sp = holo.AddComponent<Spinner>(); sp.degPerSec = 60; sp.bob = .25f;
                PointLight(new Vector3(0, 3.5f, 0), T.accent, 6, 12);
            }
            else
            {
                Cyl("ShrineBase", new Vector3(0, 1.5f, 0), 5, .6f, stoneD);
                for (int k = 0; k < 7; k++)
                {
                    float h = k == 0 ? 4.5f : Random.Range(1.8f, 3.2f);
                    Shape(PrimitiveType.Cube, "IceCrystal", new Vector3(k == 0 ? 0 : Mathf.Cos(k) * 1.1f, 1.8f + h / 2, k == 0 ? 0 : Mathf.Sin(k) * 1.1f), new Vector3(.8f, h, .8f),
                        TG("IceCrystal", T.accent, 1.6f), new Vector3(k == 0 ? 0 : Random.Range(-20, 20), k * 50, k == 0 ? 0 : Random.Range(-20, 20)), k == 0);
                }
                PointLight(new Vector3(0, 4, 0), T.accent, 7, 14);
            }
            // cover around the centre
            for (int k = 0; k < 4; k++)
            {
                var v = Quaternion.Euler(0, k * 90, 0) * new Vector3(0, 0, 9.5f);
                if (k == 3) continue;   // keep the front lane open
                var w = Cube("CentreCover", v + Vector3.up * .7f, new Vector3(4, 1.4f, .9f), stoneD, k * 90); SnowCap(w);
            }
            AddSpawn(spawns, new Vector3(0, 1.2f, -3));
        }

        static void Tower(Vector3 basePos, int side, Material wood, Material woodD, Material stone)
        {
            float h = 7.5f;
            Cube("TowerBase", basePos + Vector3.up * .5f, new Vector3(5, 1, 5), stone);
            foreach (var o in new[] { new Vector3(-2, 0, -2), new Vector3(2, 0, -2), new Vector3(-2, 0, 2), new Vector3(2, 0, 2) })
                Cube("TowerLeg", basePos + o + Vector3.up * (h / 2 + .5f), new Vector3(.45f, h, .45f), woodD);
            for (int k = 0; k < 2; k++) Shape(PrimitiveType.Cube, "Brace", basePos + new Vector3(0, 3.5f, k == 0 ? -2 : 2), new Vector3(5.2f, .2f, .2f), woodD, new Vector3(0, 0, 35), false);
            Cube("TowerDeck", basePos + Vector3.up * (h + .7f), new Vector3(6, .4f, 6), wood);
            foreach (var o in new[] { new Vector3(0, 0, -2.9f), new Vector3(0, 0, 2.9f) }) Cube("TowerRail", basePos + o + Vector3.up * (h + 1.5f), new Vector3(6, .9f, .2f), woodD, 0, true);
            foreach (var o in new[] { new Vector3(-2.9f, 0, 0), new Vector3(2.9f, 0, 0) }) Cube("TowerRail", basePos + o + Vector3.up * (h + 1.5f), new Vector3(.2f, .9f, 6), woodD, 0, true);
            foreach (var o in new[] { new Vector3(-2.6f, 0, -2.6f), new Vector3(2.6f, 0, -2.6f), new Vector3(-2.6f, 0, 2.6f), new Vector3(2.6f, 0, 2.6f) })
                Cube("RoofPost", basePos + o + Vector3.up * (h + 2.4f), new Vector3(.3f, 3.2f, .3f), woodD, 0, false);
            var roofM = TM("Roof", T.snow ? T.stoneDark : T.lava ? new Color(.25f, .22f, .28f) : new Color(.25f, .27f, .3f), .3f);
            var r1 = Cube("Roof1", basePos + Vector3.up * (h + 4.1f), new Vector3(7.2f, .4f, 7.2f), roofM, 0, false);
            var r2 = Cube("Roof2", basePos + Vector3.up * (h + 4.6f), new Vector3(5, .5f, 5), roofM, 0, false);
            var r3 = Cube("Roof3", basePos + Vector3.up * (h + 5.1f), new Vector3(2.6f, .5f, 2.6f), roofM, 0, false);
            SnowCap(r1, .1f); SnowCap(r2, .1f); SnowCap(r3, .1f);
            Cube("TowerLamp", basePos + Vector3.up * (h + 3.4f), new Vector3(.5f, .6f, .5f), TG("Lantern", new Color(1f, .75f, .35f), 3f), 0, false);
            PointLight(basePos + Vector3.up * (h + 3), new Color(1f, .75f, .4f), 3, 10);
            if (T.lava)   // team flag on top
            {
                Cube("FlagPole", basePos + Vector3.up * (h + 7f), new Vector3(.12f, 3.4f, .12f), TM("Metal", new Color(.28f, .3f, .34f), .6f), 0, false);
                Cube("Flag", basePos + new Vector3(.8f, h + 8.1f, 0), new Vector3(1.5f, 1f, .06f), M(side < 0 ? "TeamBlue" : "TeamRed", side < 0 ? BLUE : RED, .3f), 0, false);
            }
        }

        static void BackPiece(Material stone, Material stoneD, Material rock, Material rock2, Material metal, Material accent)
        {
            var c = new Vector3(0, 0, 30);
            // back island holding the centrepiece
            Cube("BackIsland", c + new Vector3(0, -2, 0), new Vector3(24, 4, 12), stone);
            Cube("BackCliff", c + new Vector3(0, -8, 1), new Vector3(18, 8, 9), rock2, 0, false);
            Cube("BackBridge", new Vector3(0, -.15f, 23), new Vector3(7, .3f, 3), TM("Wood", T.wood, .15f));
            if (T.lava)
            {
                for (int i = 0; i < 9; i++)
                    Shape(PrimitiveType.Cube, "SkullRock", c + new Vector3(Random.Range(-9f, 9f), Random.Range(2f, 6f), Random.Range(1f, 4f)), new Vector3(Random.Range(3f, 6f), Random.Range(4f, 9f), Random.Range(3f, 5f)),
                        i % 2 == 0 ? rock : rock2, new Vector3(Random.Range(-10, 10), Random.Range(0, 90), Random.Range(-10, 10)), true);
                var skullM = TM("Skull", new Color(.55f, .52f, .56f), .15f);
                Ball("Skull", c + new Vector3(0, 10, 0), new Vector3(9, 8.5f, 8), skullM, true);
                Cube("Jaw", c + new Vector3(0, 6.2f, -1.6f), new Vector3(6, 2.4f, 4.5f), skullM, 0, true);
                for (int s = -1; s <= 1; s += 2)
                {
                    Ball("EyeSocket", c + new Vector3(s * 1.8f, 10.6f, -3.6f), new Vector3(2.2f, 1.8f, 1.2f), M("GateDark", new Color(.04f, .05f, .08f)));
                    Ball("Eye", c + new Vector3(s * 1.8f, 10.6f, -3.95f), new Vector3(1.2f, 1f, .6f), TG("SkullEye", new Color(1f, .7f, .1f), 5f));
                    var horn = Shape(PrimitiveType.Capsule, "Horn", c + new Vector3(s * 4.6f, 13.3f, 0), new Vector3(1.2f, 2.6f, 1.2f), skullM, new Vector3(0, 0, -s * 40), false);
                }
                Cube("LavaMouth", c + new Vector3(0, 5.5f, -3.9f), new Vector3(2.8f, 2.4f, .4f), TG("LavaFall", T.accent, 3.5f), 0, false);
                Cube("Lavafall", c + new Vector3(0, -6f, -6.2f), new Vector3(2.6f, 24f, .6f), TG("LavaFall", T.accent, 3.5f), 0, false);
                Cube("LavaPool", new Vector3(0, .05f, 24.2f), new Vector3(4, .1f, 1.6f), TG("LavaFall", T.accent, 3.5f), 0, false);
                PointLight(c + new Vector3(0, 7, -5), T.accent, 10, 20);
                foreach (int s in new[] { -1, 1 }) { Cube("Torch", c + new Vector3(s * 7, 2.5f, -4.5f), new Vector3(.35f, 1.6f, .35f), TM("Wood", T.wood, .15f), 0, false); Ball("TorchFire", c + new Vector3(s * 7, 3.6f, -4.5f), new Vector3(.7f, .9f, .7f), TG("TorchFire", new Color(1f, .6f, .15f), 5f)); }
            }
            else if (T.jungle)
            {
                // HQ building with windows, antennas and a radar dish
                Cube("HQ", c + new Vector3(0, 3.5f, 2), new Vector3(16, 7, 8), stone);
                Cube("HQTrim", c + new Vector3(0, 7.15f, 2), new Vector3(16.4f, .3f, 8.4f), TM("Yellow", new Color(.95f, .75f, .15f), .3f), 0, false);
                Cube("HQWindows", c + new Vector3(0, 4.6f, -2.05f), new Vector3(12, 1.3f, .1f), TG("Windows", new Color(.4f, .7f, 1f), 1.2f), 0, false);
                Cube("HQDoor", c + new Vector3(0, 1.5f, -2.05f), new Vector3(3, 3, .1f), M("GateDark", new Color(.04f, .05f, .08f)), 0, false);
                Cube("HQTop", c + new Vector3(3, 8.3f, 3), new Vector3(6, 2, 4), stoneD);
                Cyl("Antenna", c + new Vector3(-4, 10, 3), .3f, 6, metal, false);
                Cyl("Antenna", c + new Vector3(-2.5f, 9, 4), .2f, 4, metal, false);
                var dish = Ball("Dish", c + new Vector3(3, 10.6f, 3), new Vector3(3.2f, .8f, 3.2f), TM("White", new Color(.9f, .9f, .92f), .4f));
                dish.transform.localRotation = Quaternion.Euler(-35, 0, 0);
                Cube("Waterfall", new Vector3(-16, -12, 18), new Vector3(3, 26, .6f), TG("Water", new Color(.55f, .85f, 1f), .5f), 35, false);
                // lighthouse on a sea stack
                var lh = new Vector3(48, 0, 46);
                Cyl("SeaStack", lh + new Vector3(0, -8, 0), 9, 22, rock, false);
                for (int k = 0; k < 4; k++) Cyl("Lighthouse", lh + new Vector3(0, 4 + k * 2, 0), 3.2f - k * .2f, 2, TM(k % 2 == 0 ? "LhRed" : "LhWhite", k % 2 == 0 ? new Color(.85f, .2f, .2f) : new Color(.95f, .95f, .95f), .3f), false);
                Cyl("LighthouseLamp", lh + new Vector3(0, 12, 0), 2.2f, 1.2f, TG("Lantern", new Color(1f, .85f, .5f), 3f), false);
            }
            else
            {
                // ice arch with a frozen waterfall
                foreach (int s in new[] { -1, 1 }) { var p = Cube("ArchPillar", c + new Vector3(s * 6, 5, 0), new Vector3(5, 10, 6), rock); SnowCap(p, .4f); }
                var top = Cube("ArchTop", c + new Vector3(0, 10.5f, 0), new Vector3(17, 3, 6.4f), rock2); SnowCap(top, .4f);
                Cube("FrozenFall", c + new Vector3(0, 4.5f, .5f), new Vector3(7, 9, 1.2f), TG("FrozenFall", new Color(.55f, .9f, 1f), 1.3f), 0, false);
                Cube("FrozenPool", new Vector3(0, .05f, 25.5f), new Vector3(8, .1f, 3), TG("Ice", T.accent, .6f), 0, false);
                PointLight(c + new Vector3(0, 5, -3), T.accent, 6, 16);
                for (int i = 0; i < 6; i++) Shape(PrimitiveType.Cube, "Mountain", new Vector3(Random.Range(-70f, 70f), Random.Range(-5f, 5f), Random.Range(60f, 90f)), new Vector3(Random.Range(18f, 30f), Random.Range(25f, 45f), Random.Range(18f, 30f)), TM("FarMountain", new Color(.75f, .82f, .97f), .3f), new Vector3(0, 45, 0), false);
            }
        }

        static void FrontBridge(Material wood, Material woodD, Material stone, Material rock, Material rock2, List<Transform> spawns)
        {
            // plank bridge from the front of the plaza to a small island with a jump pad
            for (int k = 0; k < 12; k++) Cube("Plank", new Vector3(0, -.12f, -22.6f - k * 1.0f), new Vector3(5, .24f, .9f), k % 2 == 0 ? wood : woodD);
            foreach (int s in new[] { -1, 1 })
            {
                Cube("BridgeRail", new Vector3(s * 2.6f, .7f, -28.1f), new Vector3(.18f, .15f, 11.5f), woodD, 0, false);
                for (int k = 0; k < 4; k++) Cube("BridgePost", new Vector3(s * 2.6f, .35f, -22.8f - k * 3.6f), new Vector3(.25f, .9f, .25f), woodD, 0, false);
                // glowing lamp pillars where the bridge starts
                var pil = Cube("LampPillar", new Vector3(s * 3.4f, 1.4f, -21.6f), new Vector3(1.2f, 2.8f, 1.2f), TM("StoneDark", T.stoneDark, .2f));
                Cube("LampGlow", new Vector3(s * 3.4f, 1.6f, -22.22f), new Vector3(.5f, 1.4f, .05f), TG("Accent", T.accent, 2.5f), 0, false);
                SnowCap(pil);
            }
            var isl = new Vector3(0, 0, -39);
            Cyl("FrontIsland", isl + new Vector3(0, -1.5f, 0), 13, 3, stone);
            Cyl("FrontRock", isl + new Vector3(0, -6, 0), 10, 6, rock2, false);
            // jump pad that launches you back over the centre
            var root = new GameObject("JumpPad").transform; root.SetParent(A, false); root.position = isl;
            var b = Cyl("PadBase", isl + Vector3.up * .1f, 4.6f, .2f, M("PadDark", new Color(.15f, .16f, .2f), .5f), false); b.transform.SetParent(root, true);
            var ring = Cyl("Ring", isl + Vector3.up * .22f, 3.6f, .05f, Glow("PadYellow", new Color(1f, .8f, .1f), 2.5f), false); ring.transform.SetParent(root, true);
            for (int k = 0; k < 3; k++)
                foreach (int s in new[] { -1, 1 })
                    Shape(PrimitiveType.Cube, "Chevron", isl + new Vector3(s * .45f, .27f, -.7f + k * .7f), new Vector3(1.1f, .04f, .28f), Glow("PadYellow", new Color(1f, .8f, .1f), 2.5f), new Vector3(0, s * 35, 0), false).transform.SetParent(root, true);
            var jp = root.gameObject.AddComponent<JumpPad>(); jp.launch = new Vector3(0, 21, 12); jp.radius = 2.2f;
            AddSpawn(spawns, isl + new Vector3(3.5f, 0, -1)); AddSpawn(spawns, isl + new Vector3(-3.5f, 0, -1));
            AddSpawn(spawns, new Vector3(-9, 0, -12)); AddSpawn(spawns, new Vector3(9, 0, -12)); AddSpawn(spawns, new Vector3(-11, 0, 9)); AddSpawn(spawns, new Vector3(11, 0, 9));
        }

        static void Cover(Material wood, Material woodD, Material stone, Material stoneD, Material metal)
        {
            // mirrored cover so both teams get the same
            var spots = new[] { new Vector3(7, 0, -13), new Vector3(15, 0, -9), new Vector3(16, 0, 4), new Vector3(7, 0, 13) };
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < spots.Length; i++)
                {
                    var p = new Vector3(spots[i].x * s, 0, spots[i].z);
                    if (T.jungle && i % 2 == 0)
                    {
                        // shipping container
                        var col = i == 0 ? (s < 0 ? new Color(.2f, .4f, .8f) : new Color(.75f, .2f, .2f)) : new Color(.2f, .4f, .8f);
                        var cont = Cube("Container", p + Vector3.up * 1.3f, new Vector3(6, 2.6f, 2.5f), TM("Container" + col.GetHashCode(), col, .35f), 90 * (i / 2) + 15 * s);
                        for (int k = -2; k <= 2; k++) Cube("Rib", new Vector3(k * .2f, 0, .51f), new Vector3(.04f, .95f, .02f), TM("ContainerRib", col * .75f, .3f), 0, false, cont.transform);
                    }
                    else if (i % 2 == 0)
                    {
                        var w = Cube("Barrier", p + Vector3.up * .75f, new Vector3(3.6f, 1.5f, 1), stoneD, 25 * s); SnowCap(w);
                        Cube("BarrierCap", p + Vector3.up * 1.55f, new Vector3(3.8f, .2f, 1.15f), stone, 25 * s, false);
                    }
                    else { Crate(p, 1.5f, wood, woodD, 20 * s); Crate(p + new Vector3(1.6f * s, 0, .4f), 1.2f, wood, woodD, -10 * s); Barrel(p + new Vector3(-1.4f * s, 0, -1), T.accent, metal); }
                }
        }

        static void Decor(Material rock, Material rock2, Material wood)
        {
            Material crystal = T.lava ? Glow("CrystalPurple", new Color(.7f, .35f, 1f), 2.2f) : TG("IceCrystal", T.accent, 1.6f);
            var trunk = TM("Trunk", T.lava ? new Color(.25f, .2f, .2f) : new Color(.42f, .3f, .2f), .1f);
            Vector3[] treeSpots = { new Vector3(-38, 2, -9), new Vector3(38, 2, 9), new Vector3(-19, 0, 13), new Vector3(19, 0, -13), new Vector3(-12, 0, -19), new Vector3(12, 0, 19), new Vector3(-38, 2, 9), new Vector3(38, 2, -9) };
            foreach (var p in treeSpots)
            {
                if (T.lava) DeadTree(p, trunk);
                else if (T.jungle) Palm(p, trunk);
                else Pine(p, trunk);
            }
            if (!T.jungle)
                foreach (var p in new[] { new Vector3(-20, 0, -4), new Vector3(20, 0, 4), new Vector3(-6, 0, -20.5f), new Vector3(6, 0, -20.5f), new Vector3(-36, 2, -8.5f), new Vector3(36, 2, 8.5f) })
                    for (int k = 0; k < 4; k++)
                    {
                        float h = Random.Range(1f, 2.4f);
                        Shape(PrimitiveType.Cube, "Crystal", p + new Vector3(Random.Range(-.6f, .6f), h / 2, Random.Range(-.6f, .6f)), new Vector3(.45f, h, .45f), crystal, new Vector3(Random.Range(-25, 25), Random.Range(0, 90), Random.Range(-25, 25)), false);
                    }
            else   // planters with jungle bushes
                foreach (var p in new[] { new Vector3(-4, 0, -16), new Vector3(4, 0, 16), new Vector3(-17, 0, -1), new Vector3(17, 0, 1) })
                {
                    Cube("Planter", p + Vector3.up * .5f, new Vector3(2.4f, 1, 2.4f), TM("Stone", T.stone, .25f));
                    for (int k = 0; k < 4; k++) Ball("Bush", p + new Vector3(Random.Range(-.7f, .7f), 1.3f, Random.Range(-.7f, .7f)), new Vector3(1.4f, 1f, 1.4f), TM("Leaf", new Color(.3f, .65f, .25f), .3f));
                }
            // floating rocks around the arena
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2 + .2f, r = Random.Range(52f, 75f);
                var p = new Vector3(Mathf.Cos(a) * r, Random.Range(-14f, 10f), Mathf.Sin(a) * r);
                float s = Random.Range(4f, 9f);
                Shape(PrimitiveType.Cube, "FloatRock", p, new Vector3(s, s * .5f, s), i % 2 == 0 ? rock : rock2, new Vector3(0, Random.Range(0, 90), 0), false);
                Shape(PrimitiveType.Cube, "FloatRockTip", p + Vector3.down * s * .45f, new Vector3(s * .55f, s * .6f, s * .55f), rock2, new Vector3(0, 45, 0), false);
                if (T.snow) Cube("Snow", p + Vector3.up * s * .26f, new Vector3(s * 1.02f, .25f, s * 1.02f), TM("Snow", T.cap, .5f), 0, false);
                if (!T.jungle && i % 3 == 0) Shape(PrimitiveType.Cube, "Crystal", p + Vector3.up * (s * .25f + .8f), new Vector3(.6f, 1.8f, .6f), crystal, new Vector3(15, 30, 0), false);
                if (T.jungle) Ball("Bush", p + Vector3.up * s * .3f, new Vector3(s * .5f, s * .25f, s * .5f), TM("Leaf", new Color(.3f, .65f, .25f), .3f));
            }
        }

        static void DeadTree(Vector3 p, Material trunk)
        {
            Shape(PrimitiveType.Cylinder, "Trunk", p + Vector3.up * 2.2f, new Vector3(.45f, 2.2f, .45f), trunk, new Vector3(0, 0, 6), true);
            for (int k = 0; k < 4; k++)
                Shape(PrimitiveType.Cylinder, "Branch", p + new Vector3(Mathf.Cos(k * 1.7f) * .9f, 3.6f + k * .4f, Mathf.Sin(k * 1.7f) * .9f), new Vector3(.16f, 1f, .16f), trunk, new Vector3(Mathf.Sin(k * 1.7f) * 50, 0, -Mathf.Cos(k * 1.7f) * 50), false);
        }

        static void Palm(Vector3 p, Material trunk)
        {
            Shape(PrimitiveType.Cylinder, "PalmTrunk", p + new Vector3(.5f, 2.6f, 0), new Vector3(.4f, 2.7f, .4f), trunk, new Vector3(0, 0, -10), true);
            var leaf = TM("Leaf", new Color(.3f, .65f, .25f), .3f);
            for (int k = 0; k < 6; k++)
                Shape(PrimitiveType.Sphere, "PalmLeaf", p + new Vector3(1f, 5.3f, 0) + Quaternion.Euler(0, k * 60, 0) * Vector3.forward * 1.3f, new Vector3(.8f, .18f, 2.8f), leaf, new Vector3(18, k * 60, 0), false);
        }

        static void Pine(Vector3 p, Material trunk)
        {
            Cyl("PineTrunk", p + Vector3.up * .8f, .5f, 1.6f, trunk);
            var leaf = TM("Pine", new Color(.15f, .45f, .25f), .2f); var snow = TM("Snow", T.cap, .5f);
            for (int k = 0; k < 4; k++)
            {
                float w = 3.2f - k * .7f, y = 1.6f + k * 1.15f;
                Shape(PrimitiveType.Cube, "PineLayer", p + Vector3.up * y, new Vector3(w, 1.1f, w), leaf, new Vector3(0, 45 + k * 20, 0), k == 0);
                Shape(PrimitiveType.Cube, "PineSnow", p + Vector3.up * (y + .58f), new Vector3(w * .8f, .14f, w * .8f), snow, new Vector3(0, 45 + k * 20, 0), false);
            }
        }

        static void Below()
        {
            if (T.lava)
            {
                Cube("LavaSea", new Vector3(0, -32, 0), new Vector3(600, 1, 600), TG("LavaSea", T.below, T.belowGlow), 0, false);
                for (int i = 0; i < 30; i++) Cube("LavaCrust", new Vector3(Random.Range(-150f, 150f), -31.4f, Random.Range(-150f, 150f)), new Vector3(Random.Range(6f, 20f), .4f, Random.Range(6f, 20f)), TM("Crust", new Color(.2f, .12f, .1f), .1f), Random.Range(0, 90f), false);
            }
            else
            {
                Cube("Sea", new Vector3(0, -32, 0), new Vector3(600, 1, 600), T.snow ? TG("IceSea", T.below, T.belowGlow) : TM("Ocean", T.below, .85f), 0, false);
                if (T.snow)
                    for (int i = 0; i < 40; i++) Cube("IceFloe", new Vector3(Random.Range(-120f, 120f), -31.3f, Random.Range(-120f, 120f)), new Vector3(Random.Range(3f, 9f), .6f, Random.Range(3f, 9f)), TM("Snow", T.cap, .5f), Random.Range(0, 90f), false);
            }
        }
    }
}
#endif
