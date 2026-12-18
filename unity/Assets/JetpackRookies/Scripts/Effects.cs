using System.Collections.Generic;
using UnityEngine;

namespace JetpackRookies
{
    /// Small shared helpers: sounds, tracers, puffs, explosions, URP-safe materials.
    public static class Effects
    {
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static Material Mat(Color c, float smooth = .25f)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(sh);
            m.SetColor("_BaseColor", c); m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static void Tint(GameObject g, Color c) { var r = g.GetComponent<Renderer>(); if (r) r.sharedMaterial = Mat(c); }

        public static void Play(string name, Vector3 pos, float vol = 1f)
        {
            if (!clips.TryGetValue(name, out var clip)) { clip = Resources.Load<AudioClip>("JRAudio/" + name); clips[name] = clip; }
            if (clip) AudioSource.PlayClipAtPoint(clip, pos, vol);
        }

        static Material tracerMat, tracerMatBot, flashMat;
        static Material Glow(Color hdr)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            m.SetColor("_BaseColor", hdr); m.color = hdr; return m;
        }

        /// Bright shot streak (HDR colour so the bloom makes it glow), thinner towards the target.
        public static void Tracer(Vector3 a, Vector3 b, bool bright = false)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            if (!tracerMat) tracerMat = Glow(new Color(3f, 2.3f, 1.1f));
            if (!tracerMatBot) tracerMatBot = Glow(new Color(2.2f, 1.3f, 1.3f));
            lr.sharedMaterial = bright ? tracerMat : tracerMatBot; lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.startWidth = bright ? .07f : .05f; lr.endWidth = .015f; lr.numCapVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, .07f);
        }

        /// Muzzle flash: a quick glowing burst at the gun tip, plus a flash of light for the player's own shots.
        public static void Muzzle(Vector3 p, Vector3 dir, bool withLight)
        {
            if (!flashMat) flashMat = Glow(new Color(4f, 2.6f, .9f));
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>());
            g.name = "MuzzleFlash"; g.transform.position = p + dir * .12f; g.transform.rotation = Quaternion.LookRotation(dir);
            g.transform.localScale = new Vector3(.22f, .22f, .45f) * Random.Range(.8f, 1.2f);
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = flashMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(g, .045f);
            if (withLight)
            {
                var lg = new GameObject("MuzzleLight"); lg.transform.position = p;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, .75f, .4f); l.intensity = 4f; l.range = 5f;
                Object.Destroy(lg, .05f);
            }
        }

        /// Sparks where a shot lands: white-yellow on walls, red-orange when it hits someone.
        public static void Impact(Vector3 p, Vector3 normal, bool flesh)
        {
            var c = flesh ? new Color(1f, .35f, .25f) : new Color(1f, .9f, .55f);
            for (int i = 0; i < (flesh ? 4 : 3); i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>());
                g.transform.position = p + normal * .05f; g.transform.localScale = Vector3.one * Random.Range(.05f, .1f);
                g.transform.rotation = Random.rotation;
                var r = g.GetComponent<Renderer>(); r.sharedMaterial = flesh ? (fleshMat ? fleshMat : fleshMat = Glow(new Color(2.2f, .6f, .4f))) : (sparkMat ? sparkMat : sparkMat = Glow(new Color(2.5f, 2f, 1f)));
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var rb = g.AddComponent<Rigidbody>(); rb.linearVelocity = (normal + Random.insideUnitSphere * .9f).normalized * Random.Range(3f, 6f); rb.useGravity = true;
                g.AddComponent<Shrink>();
            }
        }
        static Material fleshMat, sparkMat;

        public static void Puff(Vector3 p, Color c, int n, float size = .25f, float speed = 4f)
        {
            for (int i = 0; i < n; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(g.GetComponent<Collider>());
                g.transform.position = p; g.transform.localScale = Vector3.one * size * Random.Range(.6f, 1.3f);
                Tint(g, c);
                var rb = g.AddComponent<Rigidbody>(); rb.useGravity = false; rb.linearVelocity = Random.onUnitSphere * speed * Random.Range(.3f, 1f); rb.linearDamping = 2f;
                g.AddComponent<Shrink>();
            }
        }

        public static void Explode(Vector3 p, Soldier owner, string weapon, float radius = 6.5f, float dmg = 115f)
        {
            Puff(p, new Color(1f, .7f, .15f), 16, .6f, 9f); Puff(p, new Color(.35f, .33f, .3f), 10, .8f, 3f);
            Play("boom", p, 1f);
            foreach (var s in Object.FindObjectsByType<Soldier>(FindObjectsInactive.Exclude))
            {
                if (s.Dead) continue;
                var c = s.transform.position + Vector3.up; float d = Vector3.Distance(c, p);
                if (d < radius) { float f = 1 - d / radius; s.TakeDamage(dmg * f, owner, weapon, false, (c - p).normalized * 12f * f + Vector3.up * 6f * f); }
            }
            CameraRig.Shake(p, .7f);
        }
    }

    public class Shrink : MonoBehaviour
    {
        float t = .6f, t0;
        Vector3 s0;
        void Start() { t0 = t; s0 = transform.localScale; }
        void Update() { t -= Time.deltaTime; transform.localScale = s0 * Mathf.Max(0, t / t0); if (t <= 0) Destroy(gameObject); }
    }

    public class Grenade : MonoBehaviour
    {
        public Soldier owner;
        float fuse = 2.3f;
        void Update() { fuse -= Time.deltaTime; if (fuse <= 0 || transform.position.y < -60) { if (transform.position.y > -60) Effects.Explode(transform.position, owner, "Grenade"); Destroy(gameObject); } }
    }
}
