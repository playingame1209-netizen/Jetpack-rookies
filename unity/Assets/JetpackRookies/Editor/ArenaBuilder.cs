#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Netcode;
using Unity.Netcode.Components;

namespace JetpackRookies.EditorTools
{
    /// Menu: Jetpack Rookies > Build Arena.
    /// Builds the floating "Sky Fortress" cliff arena from simple blocks (same layout as the web version's cliff map),
    /// the player, a bot prefab, camera, light, HUD and GameManager, saves the scene and adds it to Build Settings.
    public static partial class ArenaBuilder
    {
        const string ROOT = "Assets/JetpackRookies";
        const string MODEL = ROOT + "/Models/FRONTLINE_ZERO_ROOKIE.glb";
        const string KROOT = ROOT + "/Models/Kenney/";   // CC0 models from Kenney's starter kits (kenney.nl)
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        static Material M(string name, Color c, float smooth = .2f)
        {
            if (mats.TryGetValue(name, out var m) && m) return m;
            string path = $"{ROOT}/Materials/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh); AssetDatabase.CreateAsset(m, path);
            }
            m.color = c; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m); mats[name] = m; return m;
        }

        static GameObject Block(Transform parent, string name, Vector3 center, Vector3 size, Material mat, PrimitiveType type = PrimitiveType.Cube)
        {
            var g = GameObject.CreatePrimitive(type); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = center; g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = mat; g.isStatic = true; return g;
        }
        // [centerX, centerZ, width, depth, height, baseY] like the web map format
        static GameObject Box(Transform p, float cx, float cz, float w, float d, float h, float y0, Material m, string n = "Block")
            => Block(p, n, new Vector3(cx, y0 + h / 2, cz), new Vector3(w, h, d), m);

        // Arena ids = scene names. The first one is the start scene.
        public static readonly string[] ARENAS = { "SkyIslands", "LavaKeep", "JungleOutpost", "FrostFort", "Fortress" };

        [MenuItem("Jetpack Rookies/Build ALL Arenas", priority = 0)]
        public static void BuildAll() { for (int i = ARENAS.Length - 1; i >= 0; i--) BuildScene(ARENAS[i]); }
        [MenuItem("Jetpack Rookies/Arenas/Sky Islands")] public static void Build() => BuildScene("SkyIslands");
        [MenuItem("Jetpack Rookies/Arenas/Lava Skull Keep")] public static void BuildLava() => BuildScene("LavaKeep");
        [MenuItem("Jetpack Rookies/Arenas/Jungle Outpost")] public static void BuildJungle() => BuildScene("JungleOutpost");
        [MenuItem("Jetpack Rookies/Arenas/Frost Fortress")] public static void BuildFrost() => BuildScene("FrostFort");
        [MenuItem("Jetpack Rookies/Arenas/Classic Fortress")] public static void BuildClassic() => BuildScene("Fortress");

        static Light sun;
        static List<Transform> blueSpawns = new List<Transform>(), redSpawns = new List<Transform>();

        static void BuildScene(string arenaId)
        {
            bool islands = arenaId == "SkyIslands";
            blueSpawns.Clear(); redSpawns.Clear();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            System.IO.Directory.CreateDirectory(ROOT + "/Materials"); System.IO.Directory.CreateDirectory(ROOT + "/Prefabs");
            AssetDatabase.Refresh(); mats.Clear();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material deck = M("Deck", new Color(.62f, .6f, .55f)), rock = M("Rock", new Color(.47f, .38f, .3f)), grass = M("Grass", new Color(.36f, .62f, .26f)),
                bunker = M("Bunker", new Color(.5f, .52f, .45f)), olive = M("Olive", new Color(.36f, .42f, .24f)), hazard = M("Hazard", new Color(.95f, .75f, .12f)),
                sand = M("Sandbag", new Color(.78f, .68f, .47f)), crate = M("Crate", new Color(.62f, .43f, .22f)), gcrate = M("GreenCrate", new Color(.28f, .38f, .2f)),
                metal = M("Metal", new Color(.3f, .32f, .35f), .55f), cloud = M("Cloud", new Color(1, 1, 1)), pad = M("Helipad", new Color(.22f, .24f, .27f)),
                white = M("PadMark", new Color(.95f, .95f, .9f));

            // --- lighting & sky (bright cartoon look) ---
            sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f;
            sun.color = new Color(1f, .96f, .88f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .78f, 1f); RenderSettings.ambientEquatorColor = new Color(.72f, .78f, .8f); RenderSettings.ambientGroundColor = new Color(.42f, .36f, .3f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(.66f, .83f, 1f);
            RenderSettings.fogStartDistance = 70; RenderSettings.fogEndDistance = 260; RenderSettings.fogColor = new Color(.74f, .87f, 1f);
            RenderSettings.skybox = SkyMaterial();
            var spawns = arenaId switch
            {
                "SkyIslands" => SkyIslands(),
                "Fortress" => ClassicFortress(deck, rock, grass, bunker, olive, hazard, sand, crate, gcrate, metal, cloud, pad, white),
                _ => TeamArena(Theme.Get(arenaId))
            };

            // --- soldiers ---
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MODEL);
            if (!model) Debug.LogWarning("Jetpack Rookies: the Rookie model did not import. Install glTFast (com.unity.cloud.gltfast) and reimport " + MODEL + ". Using capsule soldiers for now.");
            // network prefabs (also used offline): bots, the online player, the online match state
            System.IO.Directory.CreateDirectory(ROOT + "/Resources/Net"); AssetDatabase.Refresh();
            var botGo = MakeSoldier("NetBot", null, false);   // bots are CC0 "Bolt Bots"
            MakeNetworked(botGo);
            var prefab = PrefabUtility.SaveAsPrefabAsset(botGo, ROOT + "/Resources/Net/NetBot.prefab");
            Object.DestroyImmediate(botGo);
            var netPlayer = MakeSoldier("NetPlayer", model, true);
            var nlook = netPlayer.AddComponent<PlayerLook>();
            nlook.rookie = netPlayer.transform.Find("Rookie")?.gameObject;
            var nbot = AddRobot(netPlayer, netPlayer.GetComponent<Soldier>()); nlook.robot = nbot; if (nlook.rookie && nbot) nbot.SetActive(false);
            MakeNetworked(netPlayer);
            PrefabUtility.SaveAsPrefabAsset(netPlayer, ROOT + "/Resources/Net/NetPlayer.prefab");
            Object.DestroyImmediate(netPlayer);
            var matchGo = new GameObject("NetMatch"); matchGo.AddComponent<NetworkObject>(); matchGo.AddComponent<NetMatch>();
            PrefabUtility.SaveAsPrefabAsset(matchGo, ROOT + "/Resources/Net/NetMatch.prefab");
            Object.DestroyImmediate(matchGo);
            var player = MakeSoldier("Player", model, true);
            // the player can switch between the Rookie and a Bolt Bot in Customize
            var look = player.AddComponent<PlayerLook>();
            look.rookie = player.transform.Find("Rookie")?.gameObject;
            var botModel = AddRobot(player, player.GetComponent<Soldier>());
            look.robot = botModel; if (look.rookie && botModel) botModel.SetActive(false);
            player.transform.position = spawns[0].position;

            // --- camera, HUD, game manager ---
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .78f, 1f);
            cam.fieldOfView = 62; cam.nearClipPlane = .1f; cam.farClipPlane = 400;
            cam.clearFlags = CameraClearFlags.Skybox;
            var cad = cam.GetUniversalAdditionalCameraData(); cad.renderPostProcessing = true; cad.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            ToyLookVolume();
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>(); rig.target = player.GetComponent<Soldier>();
            var gmGo = new GameObject("Game");
            var gm = gmGo.AddComponent<GameManager>(); gm.player = player.GetComponent<Soldier>(); gm.botPrefab = prefab;
            gm.spawnPoints = spawns.ToArray(); gm.arenaCenter = Vector3.zero; gm.arenaRadius = islands ? 46 : 40;
            gm.blueSpawns = blueSpawns.ToArray(); gm.redSpawns = redSpawns.ToArray();
            var hud = gmGo.AddComponent<HUD>(); hud.player = gm.player;
            gmGo.AddComponent<Lobby>(); gm.lobbySpot = spawns[0];

            string scenePath = ROOT + "/" + arenaId + ".unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            // build list in ARENAS order (Sky Islands = start scene); the old single Arena scene is dropped
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(e => e.path == ROOT + "/Arena.unity" || e.path == scenePath);
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            list.Sort((a, b) => Order(a.path).CompareTo(Order(b.path)));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Jetpack Rookies: " + arenaId + " arena built. Press Play. (M switches Free-for-all / Survival.)");
        }


        static List<Transform> ClassicFortress(Material deck, Material rock, Material grass, Material bunker, Material olive, Material hazard,
            Material sand, Material crate, Material gcrate, Material metal, Material cloud, Material pad, Material white)
        {
            var spawns = new List<Transform>();
            // --- the floating island ---
            var arena = new GameObject("Arena").transform; const float C = 1.3f;   // same scale as the web cliff map
            Box(arena, 0, 0, 64 * C, 56 * C, 2, -2, deck, "MainDeck");
            Box(arena, 0, 0, 60 * C, 52 * C, 10, -12, rock, "CliffUpper");
            Box(arena, 0, 0, 46 * C, 40 * C, 10, -22, rock, "CliffLower");
            Box(arena, 0, 0, 28 * C, 24 * C, 10, -32, rock, "CliffTip");
            Box(arena, -22 * C, 18 * C, 18 * C, 14 * C, .3f, 0, grass, "GrassNW");
            Box(arena, 22 * C, -18 * C, 18 * C, 14 * C, .3f, 0, grass, "GrassSE");
            // central command bunker with a walkable roof + ramps
            Box(arena, 0, 0, 14 * C, 10 * C, 5, 0, bunker, "Bunker");
            Box(arena, 0, 0, 15 * C, 11 * C, .5f, 5, olive, "BunkerRoof");
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                var ramp = Block(arena, "Ramp", new Vector3(sgn * 11.5f * C, 2.5f, 0), new Vector3(9 * C, .6f, 4 * C), hazard);
                ramp.transform.localRotation = Quaternion.Euler(0, 0, sgn * 24f);
            }
            // two towers with platforms
            foreach (var t in new[] { new Vector2(-24, -16), new Vector2(24, 16) })
            {
                Box(arena, t.x * C, t.y * C, 3, 3, 9, 0, metal, "TowerLeg");
                Box(arena, t.x * C, t.y * C, 9, 9, .6f, 9, olive, "TowerDeck");
                Box(arena, t.x * C + 3.8f, t.y * C, 1.2f, 9, 1.2f, 9.6f, sand, "TowerSandbag");
            }
            // side platforms you jetpack to
            Box(arena, -30 * C, 2 * C, 8, 12, 1, 6, deck, "LedgeW"); Box(arena, 30 * C, -2 * C, 8, 12, 1, 6, deck, "LedgeE");
            // helipad
            Box(arena, 16 * C, 16 * C, 12, 12, .2f, 0, pad, "Helipad");
            Box(arena, 16 * C, 16 * C, 1.2f, 6, .05f, .2f, white, "PadH1"); Box(arena, 16 * C - 2, 16 * C, .9f, 6, .05f, .2f, white, "PadH2"); Box(arena, 16 * C + 2, 16 * C, .9f, 6, .05f, .2f, white, "PadH3");
            Box(arena, 16 * C, 16 * C, 4, .9f, .05f, .2f, white, "PadHbar");
            // cover: crates and sandbags
            var rnd = new System.Random(7);
            Vector2[] cover = { new(-12, 10), new(12, -10), new(-18, -8), new(18, 8), new(-6, -18), new(6, 18), new(-28, -20), new(28, 20), new(0, 16), new(0, -16) };
            foreach (var c in cover)
            {
                bool bag = rnd.NextDouble() < .4;
                if (bag) Box(arena, c.x * C, c.y * C, 5, 1.2f, 1.3f, 0, sand, "Sandbags");
                else { Box(arena, c.x * C, c.y * C, 2, 2, 2, 0, rnd.NextDouble() < .5 ? crate : gcrate, "Crate"); Box(arena, c.x * C + .4f, c.y * C + .2f, 1.4f, 1.4f, 1.4f, 2, crate, "CrateTop"); }
            }
            // railings on the long edges (low, so you can still fall off the short sides)
            for (int sgn = -1; sgn <= 1; sgn += 2) for (int k = -3; k <= 3; k++) Box(arena, k * 9 * C, sgn * 27.6f * C, 6 * C, .3f, 1.1f, 0, hazard, "Rail");
            // decorative clouds below the island
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2, r = 70 + (float)rnd.NextDouble() * 50;
                var cl = Block(arena, "Cloud", new Vector3(Mathf.Cos(a) * r, -25 - (float)rnd.NextDouble() * 20, Mathf.Sin(a) * r), new Vector3(18, 6, 12) * (1 + (float)rnd.NextDouble()), cloud, PrimitiveType.Sphere);
                Object.DestroyImmediate(cl.GetComponent<Collider>());
            }

            // spawn points
            Vector2[] sp = { new(-26, 20), new(26, -20), new(-26, -8), new(26, 8), new(-8, 22), new(8, -22), new(-14, 0), new(14, 0), new(0, 0), new(-30, 2), new(30, -2), new(16, 16) };
            float[] sy = { .3f, .3f, 0, 0, 0, 0, 0, 0, 5.5f, 7, 7, .2f };
            for (int i = 0; i < sp.Length; i++) { var s = new GameObject("Spawn" + i).transform; s.SetParent(arena); s.position = new Vector3(sp[i].x * C, sy[i] + .1f, sp[i].y * C); spawns.Add(s); }

            return spawns;
        }

        // ---------- Sky Islands (CC0 Kenney pieces) ----------
        static Bounds WB(GameObject g)
        {
            var rs = g.GetComponentsInChildren<Renderer>(); var b = new Bounds(g.transform.position, Vector3.zero); bool f = true;
            foreach (var r in rs) { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        /// Places a CC0 model scaled to `width` metres. top = true puts its top surface at pos (walkable platforms), else its base.
        static GameObject Place(Transform parent, string asset, Vector3 pos, float width, float yaw = 0, bool collide = true, bool top = false, float yScale = 1f)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + asset + ".glb");
            if (!src) { Debug.LogWarning("Jetpack Rookies: missing " + KROOT + asset + ".glb"); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(src); g.transform.SetParent(parent, false);
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var b = WB(g); float k = width / Mathf.Max(.001f, Mathf.Max(b.size.x, b.size.z));
            g.transform.localScale = new Vector3(k, k * yScale, k);
            b = WB(g);
            g.transform.position += pos - new Vector3(b.center.x, top ? b.max.y : b.min.y, b.center.z);
            foreach (var a in g.GetComponentsInChildren<Animation>()) Object.DestroyImmediate(a);
            foreach (var a in g.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
            if (collide) foreach (var mf in g.GetComponentsInChildren<MeshFilter>()) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; }
            foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = collide;
            return g;
        }

        static void Island(Transform p, Vector3 topCenter, float width, Material rock, Material rock2)
        {
            Place(p, "k-platform-grass-large-round", topCenter, width, Random.Range(0, 360f), true, true, .5f);
            float thick = .5f / 5f * width * .5f;   // the model is 5 wide and 0.5 high, flattened to half
            // earthy rim just under the grass, then a rocky cone hanging below (all tops stay inside the grass slab)
            void Rock(string n, Vector3 centre, Vector3 size, Material m) { var g = Block(p, n, topCenter + centre, size, m, PrimitiveType.Sphere); Object.DestroyImmediate(g.GetComponent<Collider>()); }
            Rock("IslandRim", Vector3.down * thick * 1.3f, new Vector3(width * .97f, thick * 2.2f, width * .97f), rock);
            float rv = width * .4f;
            Rock("IslandRock", Vector3.down * (thick * .7f + rv), new Vector3(width * .82f, rv * 2, width * .82f), rock2);
            Rock("IslandTip", new Vector3(width * .06f, -(thick + rv * 1.55f), -width * .04f), new Vector3(width * .36f, rv * 1.1f, width * .36f), rock2);
        }

        static List<Transform> SkyIslands()
        {
            Random.InitState(11);
            var arena = new GameObject("Arena").transform; var spawns = new List<Transform>();
            Material rock = M("IslandRock", new Color(.62f, .46f, .36f), .15f), rock2 = M("IslandRock2", new Color(.52f, .38f, .3f), .15f),
                padM = M("PadGlow", new Color(.2f, .9f, 1f), .8f);
            padM.EnableKeyword("_EMISSION"); padM.SetColor("_EmissionColor", new Color(.2f, .9f, 1f) * 2.5f); EditorUtility.SetDirty(padM);
            void Spawn(Vector3 v) { var t = new GameObject("Spawn" + spawns.Count).transform; t.SetParent(arena); t.position = v + Vector3.up * .15f; spawns.Add(t); }

            // central island
            Island(arena, Vector3.zero, 36, rock, rock2);
            for (int i = 0; i < 4; i++) { float a = (i * 90 + 20) * Mathf.Deg2Rad; Spawn(new Vector3(Mathf.Cos(a) * 12, 0, Mathf.Sin(a) * 12)); }
            // cover on the central island: a ring of low walls and four tall ones
            for (int i = 0; i < 6; i++) { float a = i * 60 * Mathf.Deg2Rad; Place(arena, "k-wall-low", new Vector3(Mathf.Cos(a) * 8.5f, 0, Mathf.Sin(a) * 8.5f), 3.6f, -i * 60 + 90); }
            foreach (var v in new[] { new Vector3(4, 0, 13), new Vector3(-4, 0, -13), new Vector3(13.5f, 0, -5), new Vector3(-13.5f, 0, 5) })
                Place(arena, "k-wall-high", v, 2.4f, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg);

            // four satellite islands at different heights, linked by stepping stones
            float[] h = { 4, 1, 6, 2 };
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90 + 45) * Mathf.Deg2Rad; var c = new Vector3(Mathf.Cos(a) * 34, h[i], Mathf.Sin(a) * 34);
                Island(arena, c, 18, rock, rock2);
                Spawn(c + new Vector3(Mathf.Cos(a) * 3, 0, Mathf.Sin(a) * 3));
                var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
                Place(arena, "k-wall-low", c + side * 4.5f - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3, 3.6f, -(i * 90 + 45) + 90);
                Place(arena, "k-wall-low", c - side * 4.5f - new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3, 3.6f, -(i * 90 + 45) + 90);
                Place(arena, "k-flag", c + side * 6f + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.5f, 1.4f, Random.Range(0, 360f), false);
                // stepping stones across the gap
                var step = new Vector3(Mathf.Cos(a) * 21.5f, h[i] * .5f - .3f, Mathf.Sin(a) * 21.5f);
                Place(arena, i % 2 == 0 ? "k-platform" : "k-platform-falling", step, 4.2f, i * 37, true, true);
                Coin(arena, step + Vector3.up * 1.6f);
                // a coin over each satellite
                Coin(arena, c + Vector3.up * 1.6f);
            }

            // two sniper decks reached by jump pads, and two mid-air ledges
            for (int sg = -1; sg <= 1; sg += 2)
            {
                var deckPos = new Vector3(sg * 15, 9.5f, 0);
                Place(arena, "k-platform-large", deckPos, 7, 0, true, true);
                Place(arena, "k-wall-low", deckPos + new Vector3(sg * 2.6f, 0, 0), 3.4f, 90);
                Spawn(deckPos);
                Coin(arena, deckPos + new Vector3(-sg * 1.5f, 1.6f, 0));
                JumpPad(arena, new Vector3(sg * 9.5f, 0, 0), new Vector3(sg * 4.2f, 23, 0), padM);
                var ledge = new Vector3(0, 6, sg * 15);
                Place(arena, "k-platform-medium", ledge, 5, 45, true, true);
                Coin(arena, ledge + Vector3.up * 1.6f);
            }

            // grass tufts (no collision)
            for (int i = 0; i < 46; i++)
            {
                float a = Random.Range(0, Mathf.PI * 2), r = Random.Range(3f, 16.5f);
                Place(arena, Random.value < .5f ? "k-grass" : "k-grass-small", new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), Random.Range(.6f, 1.2f), Random.Range(0, 360f), false);
            }
            for (int i = 0; i < 4; i++) for (int k = 0; k < 6; k++)
            {
                float a = (i * 90 + 45) * Mathf.Deg2Rad, b = Random.Range(0, Mathf.PI * 2), r = Random.Range(1f, 7.5f);
                Place(arena, "k-grass", new Vector3(Mathf.Cos(a) * 34 + Mathf.Cos(b) * r, h[i], Mathf.Sin(a) * 34 + Mathf.Sin(b) * r), Random.Range(.6f, 1.1f), Random.Range(0, 360f), false);
            }
            // clouds all around and below
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2 + Random.Range(-.1f, .1f), r = Random.Range(60f, 120f);
                Place(arena, "k-cloud", new Vector3(Mathf.Cos(a) * r, Random.Range(-28f, 24f), Mathf.Sin(a) * r), Random.Range(10f, 24f), Random.Range(0, 360f), false);
            }
            for (int i = 0; i < 8; i++) Place(arena, "k-cloud", new Vector3(Random.Range(-40f, 40f), Random.Range(-45f, -32f), Random.Range(-40f, 40f)), Random.Range(14f, 26f), 0, false);
            // a couple of drones patrolling the sky (decor)
            for (int i = 0; i < 3; i++)
            {
                var d = Place(arena, "k-enemy-flying", new Vector3(Random.Range(-30f, 30f), Random.Range(14f, 20f), Random.Range(-30f, 30f)), 1.6f, Random.Range(0, 360f), false);
                if (d) { var sp = d.AddComponent<Spinner>(); sp.degPerSec = 25; sp.bob = .6f; sp.bobSpeed = 1.3f; }
            }
            return spawns;
        }

        static void Coin(Transform p, Vector3 pos)
        {
            var c = Place(p, "k-coin", pos, .9f, 0, false);
            if (!c) return;
            var holder = new GameObject("Coin").transform; holder.SetParent(p, false); holder.position = pos + Vector3.up * .45f;
            c.transform.SetParent(holder, true);
            var sp = holder.gameObject.AddComponent<Spinner>(); sp.degPerSec = 140; sp.bob = .18f;
            holder.gameObject.AddComponent<CoinPickup>();
        }

        static void JumpPad(Transform p, Vector3 pos, Vector3 launch, Material glow)
        {
            var root = new GameObject("JumpPad").transform; root.SetParent(p, false); root.position = pos;
            var b = Block(root, "Base", new Vector3(0, .12f, 0), new Vector3(3.2f, .12f, 3.2f), M("PadBase", new Color(.92f, .93f, .96f), .7f), PrimitiveType.Cylinder);
            Object.DestroyImmediate(b.GetComponent<Collider>());
            var ring = Block(root, "Ring", new Vector3(0, .26f, 0), new Vector3(2.4f, .03f, 2.4f), glow, PrimitiveType.Cylinder);
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            var jp = root.gameObject.AddComponent<JumpPad>(); jp.launch = launch;
        }

        static Material SkyMaterial() => SkyMaterial("ToySky", new Color(.5f, .72f, 1f), new Color(.66f, .8f, .95f), 1.35f, .75f);
        static Material SkyMaterial(string name, Color sky, Color ground, float exposure, float atmosphere)
        {
            string path = ROOT + "/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Skybox/Procedural"); if (!sh) return null;
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_SunSize", .045f); m.SetFloat("_AtmosphereThickness", atmosphere); m.SetColor("_SkyTint", sky);
            m.SetColor("_GroundColor", ground); m.SetFloat("_Exposure", exposure);
            EditorUtility.SetDirty(m); return m;
        }

        /// Bright toy look: soft bloom on glowing bits, neutral tone mapping, punchier colour and a light vignette.
        static void ToyLookVolume()
        {
            string path = ROOT + "/ToyLook.asset";
            AssetDatabase.DeleteAsset(path);
            var vp = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(vp, path);
            var bloom = vp.Add<Bloom>(true); bloom.threshold.Override(.95f); bloom.intensity.Override(.7f); bloom.scatter.Override(.65f);
            var tm = vp.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            var ca = vp.Add<ColorAdjustments>(true); ca.saturation.Override(16f); ca.contrast.Override(10f); ca.postExposure.Override(.1f);
            var vg = vp.Add<Vignette>(true); vg.intensity.Override(.2f); vg.smoothness.Override(.5f);
            foreach (var c in vp.components) { c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy; AssetDatabase.AddObjectToAsset(c, vp); }
            EditorUtility.SetDirty(vp);
            var vol = new GameObject("ToyLook").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = vp;
        }

        /// NetworkObject + owner-authoritative NetworkTransform (position and turning only) + NetSoldier.
        static void MakeNetworked(GameObject go)
        {
            go.AddComponent<NetworkObject>();
            var nt = go.AddComponent<NetworkTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.SyncRotAngleX = false; nt.SyncRotAngleZ = false;
            nt.SyncScaleX = false; nt.SyncScaleY = false; nt.SyncScaleZ = false;
            nt.Interpolate = true;
            go.AddComponent<NetSoldier>();
        }

        static int Order(string path)
        {
            for (int i = 0; i < ARENAS.Length; i++) if (path.EndsWith("/" + ARENAS[i] + ".unity")) return i;
            return 99;
        }

        static GameObject AddRobot(GameObject go, Soldier s)
        {
            var robot = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-character.glb"); if (!robot) return null;
            var m = (GameObject)PrefabUtility.InstantiatePrefab(robot); m.name = "BoltBot"; m.transform.SetParent(go.transform, false);
            foreach (var col in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            var br = m.AddComponent<BotRig>(); br.soldier = s;
            br.blaster = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-blaster.glb");
            br.repeater = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-blaster-repeater.glb");
            return m;
        }

        static GameObject MakeSoldier(string name, GameObject model, bool isPlayer)
        {
            var go = new GameObject(name);
            var cc = go.AddComponent<CharacterController>(); cc.height = 2.2f; cc.radius = .45f; cc.center = new Vector3(0, 1.1f, 0); cc.stepOffset = .5f; cc.slopeLimit = 50;
            var s = go.AddComponent<Soldier>(); s.displayName = isPlayer ? "You" : "Bot"; s.isPlayer = isPlayer;
            if (isPlayer) go.AddComponent<PlayerBrain>(); else go.AddComponent<BotBrain>();
            var robot = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-character.glb");
            var blaster = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-blaster.glb");
            var repeater = AssetDatabase.LoadAssetAtPath<GameObject>(KROOT + "k-blaster-repeater.glb");
            if (!model && robot) AddRobot(go, s);
            else if (model)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(model); m.name = "Rookie"; m.transform.SetParent(go.transform, false);
                foreach (var col in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                var rr = m.AddComponent<RookieRig>(); rr.soldier = s; rr.gunModel = blaster; rr.gunModel2 = repeater;
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.transform.SetParent(go.transform, false);
                body.transform.localPosition = new Vector3(0, 1.1f, 0); body.transform.localScale = new Vector3(.9f, 1.1f, .9f);
                Object.DestroyImmediate(body.GetComponent<Collider>()); body.GetComponent<Renderer>().sharedMaterial = M(isPlayer ? "PlayerBody" : "BotBody", isPlayer ? new Color(1, .8f, .15f) : new Color(.9f, .3f, .25f));
                var visor = GameObject.CreatePrimitive(PrimitiveType.Cube); visor.transform.SetParent(go.transform, false);
                visor.transform.localPosition = new Vector3(0, 1.75f, .38f); visor.transform.localScale = new Vector3(.6f, .2f, .15f);
                Object.DestroyImmediate(visor.GetComponent<Collider>()); visor.GetComponent<Renderer>().sharedMaterial = M("Visor", new Color(.1f, .15f, .25f), .9f);
            }
            return go;
        }
    }
}
#endif
