using UnityEngine;

namespace JetpackRookies
{
    /// Drives the CC0 Kenney robot (k-character.glb) as a "Bolt Bot": scales it to soldier height, gives it a random paint job,
    /// builds a jetpack with flames on its back, puts a blaster in its hands and animates idle / run / jump / jetpack / hit / shoot.
    public class BotRig : MonoBehaviour
    {
        public Soldier soldier;
        public GameObject blaster, repeater;   // set by the arena builder
        public float height = 2.15f;
        public Color tint = Color.clear;       // clear = pick a random paint job

        public static readonly Color[] PAINT = {
            new Color(1f,.45f,.4f), new Color(.45f,.75f,1f), new Color(.55f,1f,.55f), new Color(1f,.85f,.35f),
            new Color(.85f,.55f,1f), new Color(1f,.65f,.3f), new Color(.4f,1f,.9f), new Color(1f,.6f,.85f) };

        Transform legL, legR, torso, armL, armR, antenna, gunPivot, flameL, flameR;
        Quaternion rLL, rLR, rT, rAL, rAR, rAn; Vector3 torso0;
        GameObject gunA, gunB; float walk, airTime, land; int shown = -1;
        Renderer[] body; Color gunTint = Color.white, flameCol = new Color(1f, .6f, .15f); bool rainbow, started;

        Transform Find(string n) { foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }

        Bounds WorldBounds()
        {
            var rs = GetComponentsInChildren<Renderer>(); var b = new Bounds(transform.position, Vector3.zero); bool first = true;
            foreach (var r in rs) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
            return b;
        }

        void Start()
        {
            if (!soldier) soldier = GetComponentInParent<Soldier>();
            var root = transform.root; var rootRot = root.rotation; root.rotation = Quaternion.identity;   // measure upright, facing +Z
            foreach (var a in GetComponentsInChildren<Animation>()) a.enabled = false;
            foreach (var a in GetComponentsInChildren<Animator>()) a.enabled = false;
            // stand on the soldier's feet at the right height
            var b = WorldBounds(); if (b.size.y > .01f) transform.localScale *= height / b.size.y;
            b = WorldBounds(); transform.position += new Vector3(0, transform.parent ? transform.parent.position.y - b.min.y : -b.min.y, 0);

            legL = Find("leg-left"); legR = Find("leg-right"); torso = Find("torso"); armL = Find("arm-left"); armR = Find("arm-right"); antenna = Find("antenna");
            if (legL) rLL = legL.localRotation; if (legR) rLR = legR.localRotation; if (torso) { rT = torso.localRotation; torso0 = torso.localPosition; }
            if (armL) rAL = armL.localRotation; if (armR) rAR = armR.localRotation; if (antenna) rAn = antenna.localRotation;

            // paint job (multiplies the colour atlas, so the face and details stay readable)
            if (tint.a == 0) tint = PAINT[Random.Range(0, PAINT.Length)];
            body = GetComponentsInChildren<Renderer>();

            var parentForGear = torso ? torso : transform;
            // jetpack: two tanks on the back with flames that light up while jetting
            for (int i = -1; i <= 1; i += 2)
            {
                var tank = Prim(PrimitiveType.Capsule, parentForGear, new Vector3(i * .13f, .32f, -.38f), new Vector3(.15f, .13f, .15f), new Color(.92f, .93f, .96f), .7f);
                Prim(PrimitiveType.Sphere, tank, new Vector3(0, .95f, 0), new Vector3(.9f, .35f, .9f), tint, .6f);
                var fl = Prim(PrimitiveType.Sphere, tank, new Vector3(0, -1.25f, 0), new Vector3(.7f, 1.4f, .7f), new Color(1f, .6f, .15f), 0, true);
                if (i < 0) flameL = fl; else flameR = fl;
            }
            // hands hold the blaster in front of the chest
            gunPivot = new GameObject("GunPivot").transform; gunPivot.SetParent(parentForGear, false);
            gunPivot.position = transform.TransformPoint(new Vector3(.12f, .42f, .42f));
            gunA = Gun(blaster, .8f); gunB = Gun(repeater, .9f);
            root.rotation = rootRot;
            started = true; ApplyLook();
        }

        /// Paint, blaster skin and flame colour (the player's cosmetics; bots keep a random paint job).
        public void SetLook(Color paint, Color gun, Color flame, bool rainbowFlame)
        {
            tint = paint; gunTint = gun; flameCol = flame; rainbow = rainbowFlame;
            if (started) ApplyLook();
        }

        static void Tint(Renderer[] rs, Color c)
        {
            if (rs == null) return; var mpb = new MaterialPropertyBlock();
            foreach (var r in rs) { if (!r) continue; r.GetPropertyBlock(mpb); mpb.SetColor("baseColorFactor", c); mpb.SetColor("_BaseColor", c); r.SetPropertyBlock(mpb); }
        }

        void ApplyLook()
        {
            Tint(body, Color.Lerp(Color.white, tint, .65f));
            var gc = Color.Lerp(Color.white, gunTint, .75f);
            if (gunA) Tint(gunA.GetComponentsInChildren<Renderer>(true), gc); if (gunB) Tint(gunB.GetComponentsInChildren<Renderer>(true), gc);
            SetFlame(flameCol);
        }

        void SetFlame(Color c)
        {
            foreach (var f in new[] { flameL, flameR })
            {
                if (!f) continue; var m = f.GetComponent<Renderer>().material;
                m.SetColor("_BaseColor", c); m.SetColor("_EmissionColor", c * 4f);
            }
        }

        GameObject Gun(GameObject src, float len)
        {
            if (!src) return null;
            var g = Instantiate(src, gunPivot); g.name = src.name;
            foreach (var col in g.GetComponentsInChildren<Collider>()) Destroy(col);
            g.transform.localRotation = Quaternion.identity; g.transform.localScale = Vector3.one;
            var rs = g.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return g;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float k = len / Mathf.Max(.001f, b.size.z); g.transform.localScale = Vector3.one * k;   // len in metres
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            g.transform.position += gunPivot.position - b.center + gunPivot.forward * b.extents.z * .3f;   // grip near the hands, barrel forward
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var mz = new GameObject("Muzzle").transform; mz.SetParent(g.transform, false);
            mz.position = b.center + gunPivot.forward * b.extents.z + Vector3.up * b.extents.y * .25f;
            return g;
        }

        static Transform Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, float smooth, bool glow = false)
        {
            var g = GameObject.CreatePrimitive(t); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var m = Effects.Mat(c, smooth);
            if (glow) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * 4f); }
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (glow) g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        static float K(float k) => 1 - Mathf.Exp(-k * Time.deltaTime);

        void LateUpdate()
        {
            if (!soldier || !torso) return;
            var s = soldier; float t = Time.time;
            float sp = s.Grounded ? Mathf.Clamp01(new Vector2(s.Velocity.x, s.Velocity.z).magnitude / 7f) : 0;
            if (s.Grounded) { if (airTime > .25f) land = Mathf.Min(1, airTime / .7f); airTime = 0; } else airTime += Time.deltaTime;
            land = Mathf.Max(0, land - Time.deltaTime * 4f); walk += Time.deltaTime * sp * 12f;

            float leg = 0, legSplit = 0, bob = 0, lean = 0, sway = 0, ant = 0;
            if (!s.Grounded) { if (s.Jetting) { leg = 25; lean = 10; ant = Mathf.Sin(t * 30) * 18; } else { leg = 35; legSplit = 20; ant = 25; } }
            else if (sp > .1f) { float w = Mathf.Sin(walk); legSplit = w * 40 * sp; bob = Mathf.Abs(w) * .05f; lean = 8 * sp; sway = w * 5; ant = -w * 15; }
            else { bob = Mathf.Sin(t * 3) * .015f; ant = Mathf.Sin(t * 2.2f) * 8; }
            bob -= land * .08f;
            if (s.HurtFlash > 0) { sway += Mathf.Sin(t * 40) * 12; }

            if (legL) legL.localRotation = Quaternion.Slerp(legL.localRotation, rLL * Quaternion.Euler(-leg + legSplit, 0, 0), K(18));
            if (legR) legR.localRotation = Quaternion.Slerp(legR.localRotation, rLR * Quaternion.Euler(-leg - legSplit, 0, 0), K(18));
            torso.localRotation = Quaternion.Slerp(torso.localRotation, rT * Quaternion.Euler(lean, 0, sway), K(14));
            torso.localPosition = Vector3.Lerp(torso.localPosition, torso0 + Vector3.up * bob / Mathf.Max(.001f, transform.lossyScale.y), K(20));
            if (antenna) antenna.localRotation = Quaternion.Slerp(antenna.localRotation, rAn * Quaternion.Euler(ant * .3f, 0, ant), K(10));

            // both stubby arms reach forward to the blaster, following the aim pitch
            float pitch = Mathf.Clamp(s.Pitch, -60, 60); float kick = s.ShotFlash > 0 ? 6 : 0;
            if (armR) armR.localRotation = Quaternion.Slerp(armR.localRotation, rAR * Quaternion.Euler(-pitch * .5f, -60, 0), K(20));
            if (armL) armL.localRotation = Quaternion.Slerp(armL.localRotation, rAL * Quaternion.Euler(-pitch * .5f, 70, 0), K(20));
            if (gunPivot) gunPivot.localRotation = Quaternion.Slerp(gunPivot.localRotation, Quaternion.Euler(-pitch - lean - kick, 0, 0), K(25));

            int want = s.Weapon == null ? 0 : (s.Weapon.id == WeaponId.SMG || s.Weapon.id == WeaponId.Shotgun) ? 1 : 0;
            if (want != shown)
            {
                shown = want; if (gunA) gunA.SetActive(want == 0 || !gunB); if (gunB) gunB.SetActive(want == 1);
                var g = want == 1 && gunB ? gunB : gunA; if (g) s.muzzle = g.transform.Find("Muzzle");
            }
            if (rainbow && s.Jetting) SetFlame(Color.HSVToRGB(Time.time * .8f % 1f, .8f, 1f));

            float f = s.Jetting ? 1f + Mathf.Abs(Mathf.Sin(t * 28)) * .5f : 0f;
            if (flameL) { flameL.gameObject.SetActive(f > 0); flameL.localScale = new Vector3(.7f, 1.4f * f, .7f); }
            if (flameR) { flameR.gameObject.SetActive(f > 0); flameR.localScale = new Vector3(.7f, 1.4f * (f > 0 ? 1f + Mathf.Abs(Mathf.Sin(t * 28 + 1)) * .5f : 0), .7f); }
        }
    }
}
