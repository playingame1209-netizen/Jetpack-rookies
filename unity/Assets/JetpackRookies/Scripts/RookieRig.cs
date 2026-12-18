using System.Collections.Generic;
using UnityEngine;

namespace JetpackRookies
{
    /// C# port of FRONTLINE_ZERO_ROOKIE_ANIMATIONS.gd. Put it on the imported FRONTLINE_ZERO_ROOKIE model (child of the soldier).
    /// It groups the named parts under pivots and animates them from the Soldier's state:
    /// idle, run, jump, jetpack, aim, shoot, hit, fall, victory and reload.
    public class RookieRig : MonoBehaviour
    {
        public Soldier soldier;
        public bool victory;
        public GameObject gunModel, gunModel2;   // CC0 blasters (rifle/sniper, smg/shotgun); toy-block rifle if empty
        GameObject gA, gB; int shown = -1;
        Color paint = Color.clear, gunTint = Color.white, flameCol = new Color(.4f, .9f, 1f); bool rainbow, started, looked;

        static readonly Dictionary<string, string[]> PARTS = new Dictionary<string, string[]>
        {
            {"left_leg", new[]{"Leg_L_core","Leg_L_capA","Leg_L_capB","KneePad_L","Boot_L","BootToe_L"}},
            {"right_leg", new[]{"Leg_R_core","Leg_R_capA","Leg_R_capB","KneePad_R","Boot_R","BootToe_R"}},
            {"left_arm", new[]{"Shoulder_L","UpperArm_L_core","UpperArm_L_capA","UpperArm_L_capB","Forearm_L_core","Forearm_L_capA","Forearm_L_capB","Glove_L"}},
            {"right_arm", new[]{"Shoulder_R","UpperArm_R_core","UpperArm_R_capA","UpperArm_R_capB","Forearm_R_core","Forearm_R_capA","Forearm_R_capB","Glove_R"}},
            {"head", new[]{"Head","Ear_L","Ear_R","EyeWhite_L","Pupil_L","EyeGlint_L","Brow_L_core","Brow_L_capA","Brow_L_capB","EyeWhite_R","Pupil_R","EyeGlint_R","Brow_R_core","Brow_R_capA","Brow_R_capB","Mouth","HelmetDome","HelmetBrim","HelmetFrontRim","HelmetEarGuard_L","HelmetEarGuard_R"}}
        };
        // Pivot points from the script. The model is authored facing -Z; the soldier object faces +Z, so the model is turned 180 degrees.
        static readonly Dictionary<string, Vector3> PIVOTS = new Dictionary<string, Vector3>
        {
            {"left_leg", new Vector3(-.22f,.82f,0)}, {"right_leg", new Vector3(.22f,.82f,0)},
            {"left_arm", new Vector3(-.40f,1.30f,0)}, {"right_arm", new Vector3(.40f,1.30f,0)}, {"head", new Vector3(0,1.90f,0)}
        };

        readonly Dictionary<string, Transform> pivots = new Dictionary<string, Transform>();
        Transform body, energyL, energyR, upper;
        float walk, land, airTime;
        float front = -1;                                    // +1 if the model faces local +Z, -1 if -Z (measured at start)
        readonly Dictionary<string, float> side = new Dictionary<string, float>();  // +1 / -1: which side each arm is on

        Transform Find(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
        // Parts store their shape in the mesh, not the transform, so measure them by their renderer bounds.
        Vector3 Center(string n) { var t = Find(n); var r = t ? t.GetComponentInChildren<Renderer>() : null; return r ? transform.InverseTransformPoint(r.bounds.center) : Vector3.zero; }

        void Start()
        {
            if (!soldier) soldier = GetComponentInParent<Soldier>();
            // Which way does this import face? Eyes are in front, the backpack behind.
            front = Mathf.Sign(Center("EyeWhite_L").z - Center("Backpack").z); if (front == 0) front = -1;
            // The soldier walks along +Z, so turn a model that faces -Z around once.
            if (front < 0) { transform.localRotation = Quaternion.Euler(0, 180, 0); }
            float mirror = Mathf.Sign(Center("Shoulder_L").x); if (mirror == 0) mirror = -1;   // -1 when left is at -X, as authored
            side["left_arm"] = mirror; side["right_arm"] = -mirror;
            upper = new GameObject("AnimPivot_body").transform; upper.SetParent(transform, false);
            foreach (var kv in PARTS)
            {
                var pv = new GameObject("AnimPivot_" + kv.Key).transform;
                var pp = PIVOTS[kv.Key]; if (kv.Key.StartsWith("left") || kv.Key.StartsWith("right")) pp.x = Mathf.Abs(pp.x) * (kv.Key.StartsWith("left") ? (side["left_arm"]) : side["right_arm"]);
                pv.SetParent(kv.Key.EndsWith("leg") ? transform : upper, false); pv.localPosition = pp;
                pivots[kv.Key] = pv;
                foreach (var n in kv.Value) { var p = Find(n); if (p) p.SetParent(pv, true); }
            }
            // everything else (torso, vest, backpack, energy cells...) bobs with the upper body
            var rest = new List<Transform>();
            foreach (Transform c in transform) if (c != upper && !pivots.ContainsValue(c)) rest.Add(c);
            foreach (var c in rest) if (c.GetComponentInChildren<Renderer>()) c.SetParent(upper, true);
            body = upper; energyL = Find("EnergyGlow_L"); energyR = Find("EnergyGlow_R");
            // Chunky toy rifle in the right glove, pointing along the arm so it aims when the arm raises.
            var rp = pivots["right_arm"]; var gun = new GameObject("Gun").transform; gun.SetParent(rp, false);
            gun.position = transform.TransformPoint(Center("Glove_R")); gun.localRotation = Quaternion.Euler(90, 0, 0);
            void Part(Vector3 size, Vector3 pos, Color c) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(gun, false); g.transform.localScale = size; g.transform.localPosition = pos; Effects.Tint(g, c); }
            if (gunModel)
            {
                var rootT = transform.root; var rr = rootT.rotation; rootT.rotation = Quaternion.identity;
                gA = Blaster(gunModel, gun, 1.05f); gB = Blaster(gunModel2, gun, 1.1f);
                rootT.rotation = rr; started = true; if (looked) ApplyLook(); return;
            }
            Part(new Vector3(.14f, .18f, .75f), new Vector3(0, .05f, .25f), new Color(.17f, .18f, .2f));
            Part(new Vector3(.07f, .07f, .45f), new Vector3(0, .08f, .8f), new Color(.12f, .12f, .13f));
            Part(new Vector3(.1f, .22f, .12f), new Vector3(0, -.12f, .3f), new Color(.17f, .18f, .2f));
            Part(new Vector3(.12f, .16f, .3f), new Vector3(0, 0, -.2f), new Color(.42f, .29f, .16f));
            var m0 = new GameObject("Muzzle").transform; m0.SetParent(gun, false); m0.localPosition = new Vector3(0, .08f, 1.05f); soldier.muzzle = m0;
            started = true; if (looked) ApplyLook();
        }

        // Scales a blaster model so it is `len` metres long and lines it up with the arm (barrel along the gun's +Z).
        static GameObject Blaster(GameObject src, Transform gun, float len)
        {
            if (!src) return null;
            var g = Instantiate(src, gun); foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
            g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; g.transform.localScale = Vector3.one;
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return g;
            // measure along the gun's own forward axis
            Bounds B() { var b = new Bounds(gun.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
                foreach (var r in rs) { var bb = r.bounds; for (int i = 0; i < 8; i++) b.Encapsulate(gun.InverseTransformPoint(bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2f - 1)))); } return b; }
            var lb = B(); float lenLocal = len / Mathf.Max(.001f, gun.lossyScale.z);
            g.transform.localScale = Vector3.one * (lenLocal / Mathf.Max(.001f, lb.size.z));
            lb = B(); g.transform.localPosition -= new Vector3(lb.center.x, lb.center.y, lb.center.z - lb.extents.z * .45f);   // grip in the glove
            lb = B();
            var mz = new GameObject("Muzzle").transform; mz.SetParent(g.transform, false);
            mz.position = gun.TransformPoint(new Vector3(lb.center.x, lb.center.y + lb.extents.y * .25f, lb.max.z));
            return g;
        }

        // ---- cosmetics: suit paint, blaster skin, jetpack glow ----
        static readonly string[] SUIT = { "Helmet", "Vest", "Torso", "Backpack", "Shoulder", "UpperArm", "Forearm", "Leg_", "Pouch", "Belt", "Chest", "Body", "Strap" };
        static readonly string[] SKIP = { "Eye", "Pupil", "Brow", "Mouth", "Glint", "Energy", "Glove", "Boot", "Ear", "Head" };
        static bool IsSuit(string n)
        {
            foreach (var k in SKIP) if (n.Contains(k) && !n.StartsWith("Helmet")) return false;
            foreach (var k in SUIT) if (n.Contains(k)) return true;
            return false;
        }
        static void Tint(Renderer r, Color c)
        {
            var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
            mpb.SetColor("baseColorFactor", c); mpb.SetColor("_BaseColor", c); r.SetPropertyBlock(mpb);
        }
        public void SetLook(Color suit, Color gun, Color flame, bool rainbowFlame)
        {
            paint = suit; gunTint = gun; flameCol = flame; rainbow = rainbowFlame; looked = true;
            if (started) ApplyLook();
        }
        void ApplyLook()
        {
            var suit = Color.Lerp(Color.white, paint, .7f);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (gA && r.transform.IsChildOf(gA.transform) || gB && r.transform.IsChildOf(gB.transform)) { Tint(r, Color.Lerp(Color.white, gunTint, .75f)); continue; }
                if (paint.a > 0 && IsSuit(r.gameObject.name)) Tint(r, suit);
            }
            SetGlow(flameCol);
        }
        void SetGlow(Color c)
        {
            foreach (var t in new[] { energyL, energyR })
            {
                if (!t) continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                {
                    var mpb = new MaterialPropertyBlock(); r.GetPropertyBlock(mpb);
                    mpb.SetColor("baseColorFactor", c); mpb.SetColor("_BaseColor", c); mpb.SetColor("emissiveFactor", c * 2f); mpb.SetColor("_EmissionColor", c * 2f);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        static float E(float cur, float target, float k) => Mathf.Lerp(cur, target, 1 - Mathf.Exp(-k * Time.deltaTime * 60f));

        void LateUpdate()
        {
            if (!soldier || pivots.Count == 0) return;
            float t = Time.time; var s = soldier;
            float sp = s.Grounded ? Mathf.Clamp01(new Vector2(s.Velocity.x, s.Velocity.z).magnitude / 7f) : 0;
            if (s.Grounded) { if (airTime > .25f) land = Mathf.Min(1, airTime / .7f); airTime = 0; } else airTime += Time.deltaTime;
            land = Mathf.Max(0, land - Time.deltaTime * 4f);
            walk += Time.deltaTime * sp * 11f;
            bool hit = s.HurtFlash > 0, shoot = s.ShotFlash > 0, reload = s.Reloading;
            float pitch = s.Pitch * Mathf.Deg2Rad;

            float lL = 0, lR = 0, by = 0, hz = 0, hx = pitch * .3f, bx = 0;
            string state = victory ? "victory" : !s.Grounded ? (s.Jetting ? "jetpack" : s.Velocity.y > .5f ? "jump" : s.Velocity.y < -8f ? "fall" : "jump") : sp > .1f ? "run" : "idle";
            switch (state)
            {
                case "run": { float sw = Mathf.Sin(walk); lL = sw * .65f; lR = -sw * .65f; by = Mathf.Abs(sw) * .075f; hz = sw * .035f; bx = -.1f * sp; break; }
                case "idle": by = Mathf.Sin(t * 2.8f) * .025f; hz = Mathf.Sin(t * 1.4f) * .035f; break;
                case "jump": lL = .65f; lR = .85f; hz = Mathf.Sin(t * 5) * .04f; break;
                case "jetpack": lL = lR = .35f; bx = -.06f + Mathf.Sin(t * 18) * .035f; break;
                case "fall": lL = -.8f; lR = .5f; hz = .25f; break;
                case "victory": by = Mathf.Abs(Mathf.Sin(t * 7)) * .14f; hz = Mathf.Sin(t * 7) * .12f; break;
            }
            lL += .12f * land; lR += .12f * land; by -= land * .14f;
            if (hit) { lL += .2f; lR -= .25f; hz += Mathf.Sin(t * 24) * .22f; }
            if (reload) hx -= .12f;

            // Rotations in radians, applied as local Euler (degrees). Positive X raises a limb towards the model's front.
            SetRot(pivots["left_leg"], lL, 0, 0, 18); SetRot(pivots["right_leg"], lR, 0, 0, 18);
            body.localPosition = new Vector3(0, E(body.localPosition.y, by, 20), shoot ? Mathf.Sin(t * 35) * .018f : 0);
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(-front * bx * Mathf.Rad2Deg, 0, 0), 1 - Mathf.Exp(-15 * Time.deltaTime));
            SetRot(pivots["head"], hx, 0, hz, 18);

            float aim = 1.34f + pitch * .9f;
            for (int i = 0; i < 2; i++)
            {
                string an = i == 0 ? "left_arm" : "right_arm"; var A = pivots[an];
                float sd = side[an];   // +1 = arm on +X side
                float ph = i == 0 ? Mathf.PI : 0;
                float x, z;
                if (state == "victory") { x = 2.7f + Mathf.Sin(t * 7 + ph) * .45f; z = sd * .25f; }
                else if (state == "fall") { x = .25f; z = sd * (1.45f + Mathf.Sin(t * 9 + ph) * .2f); }
                else
                {
                    x = aim; z = -sd * (i == 1 ? .5f : .62f);
                    if (state == "idle") x += Mathf.Sin(t * 1.8f + ph) * .045f;
                    if (state == "jetpack") x += .1f;
                    if (reload) { if (i == 1) { x -= .55f; z -= sd * .35f; } else x -= .2f; }
                    if (shoot && i == 1) x += Mathf.Sin(t * 35) * .1f;
                }
                if (hit) z += sd * .8f;
                SetRot(A, x, 0, z, 20);
            }
            if (gA)
            {
                int want = s.Weapon != null && (s.Weapon.id == WeaponId.SMG || s.Weapon.id == WeaponId.Shotgun) && gB ? 1 : 0;
                if (want != shown)
                {
                    shown = want; gA.SetActive(want == 0); if (gB) gB.SetActive(want == 1);
                    var g = want == 1 && gB ? gB : gA; s.muzzle = g.transform.Find("Muzzle");
                }
            }
            if (rainbow) SetGlow(Color.HSVToRGB(Time.time * .8f % 1f, .8f, 1f));
            bool jet = s.Jetting;
            float pulse = jet ? 1 + Mathf.Abs(Mathf.Sin(t * 16)) * .35f : 1;
            if (energyL) energyL.localScale = new Vector3(energyL.localScale.x, pulse, energyL.localScale.z);
            if (energyR) energyR.localScale = new Vector3(energyR.localScale.x, jet ? 1 + Mathf.Abs(Mathf.Sin(t * 16 + .4f)) * .35f : 1, energyR.localScale.z);
        }

        // x > 0 swings a hanging limb towards the model's front (or tips the head up); z > 0 swings it towards +X.
        // In Unity a +X rotation tips -Y towards -Z, so the sign depends on which way the model faces.
        void SetRot(Transform p, float x, float y, float z, float k)
        {
            var target = Quaternion.Euler(-front * x * Mathf.Rad2Deg, y * Mathf.Rad2Deg, z * Mathf.Rad2Deg);
            p.localRotation = Quaternion.Slerp(p.localRotation, target, 1 - Mathf.Exp(-k * Time.deltaTime));
        }
    }
}
