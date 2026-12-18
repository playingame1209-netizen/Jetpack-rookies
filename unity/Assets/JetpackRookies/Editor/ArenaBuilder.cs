#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace JetpackRookies.EditorTools
{
    /// Menu: Jetpack Rookies > Build Arena.
    /// Builds the floating "Sky Fortress" cliff arena from simple blocks (same layout as the web version's cliff map),
    /// the player, a bot prefab, camera, light, HUD and GameManager, saves the scene and adds it to Build Settings.
    public static class ArenaBuilder
    {
        const string ROOT = "Assets/JetpackRookies";
        const string MODEL = ROOT + "/Models/FRONTLINE_ZERO_ROOKIE.glb";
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

        [MenuItem("Jetpack Rookies/Build Arena")]
        public static void Build()
        {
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
            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.6f;
            sun.color = new Color(1f, .96f, .88f); sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .78f, 1f); RenderSettings.ambientEquatorColor = new Color(.72f, .78f, .8f); RenderSettings.ambientGroundColor = new Color(.42f, .36f, .3f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(.66f, .83f, 1f);
            RenderSettings.fogStartDistance = 60; RenderSettings.fogEndDistance = 220; RenderSettings.skybox = null;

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
            var spawns = new List<Transform>();
            Vector2[] sp = { new(-26, 20), new(26, -20), new(-26, -8), new(26, 8), new(-8, 22), new(8, -22), new(-14, 0), new(14, 0), new(0, 0), new(-30, 2), new(30, -2), new(16, 16) };
            float[] sy = { .3f, .3f, 0, 0, 0, 0, 0, 0, 5.5f, 7, 7, .2f };
            for (int i = 0; i < sp.Length; i++) { var s = new GameObject("Spawn" + i).transform; s.SetParent(arena); s.position = new Vector3(sp[i].x * C, sy[i] + .1f, sp[i].y * C); spawns.Add(s); }

            // --- soldiers ---
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(MODEL);
            if (!model) Debug.LogWarning("Jetpack Rookies: the Rookie model did not import. Install glTFast (com.unity.cloud.gltfast) and reimport " + MODEL + ". Using capsule soldiers for now.");
            var botGo = MakeSoldier("Bot", model, false);
            var prefab = PrefabUtility.SaveAsPrefabAsset(botGo, ROOT + "/Prefabs/Bot.prefab");
            Object.DestroyImmediate(botGo);
            var player = MakeSoldier("Player", model, true);
            player.transform.position = spawns[6].position;

            // --- camera, HUD, game manager ---
            var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .78f, 1f);
            cam.fieldOfView = 62; cam.nearClipPlane = .1f; cam.farClipPlane = 400;
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>(); rig.target = player.GetComponent<Soldier>();
            var gmGo = new GameObject("Game");
            var gm = gmGo.AddComponent<GameManager>(); gm.player = player.GetComponent<Soldier>(); gm.botPrefab = prefab;
            gm.spawnPoints = spawns.ToArray(); gm.arenaCenter = Vector3.zero; gm.arenaRadius = 40;
            var hud = gmGo.AddComponent<HUD>(); hud.player = gm.player;

            string scenePath = ROOT + "/Arena.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(s => s.path == scenePath)) { list.Insert(0, new EditorBuildSettingsScene(scenePath, true)); EditorBuildSettings.scenes = list.ToArray(); }
            AssetDatabase.SaveAssets();
            Debug.Log("Jetpack Rookies: arena built. Press Play. (M switches Free-for-all / Survival.)");
        }

        static GameObject MakeSoldier(string name, GameObject model, bool isPlayer)
        {
            var go = new GameObject(name);
            var cc = go.AddComponent<CharacterController>(); cc.height = 2.2f; cc.radius = .45f; cc.center = new Vector3(0, 1.1f, 0); cc.stepOffset = .5f; cc.slopeLimit = 50;
            var s = go.AddComponent<Soldier>(); s.displayName = isPlayer ? "You" : "Bot"; s.isPlayer = isPlayer;
            if (isPlayer) go.AddComponent<PlayerBrain>(); else go.AddComponent<BotBrain>();
            if (model)
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(model); m.name = "Rookie"; m.transform.SetParent(go.transform, false);
                foreach (var col in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                var rr = m.AddComponent<RookieRig>(); rr.soldier = s;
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
