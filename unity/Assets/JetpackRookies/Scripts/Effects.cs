using System.Collections.Generic;
using UnityEngine;

namespace JetpackRookies
{
    /// Small shared helpers: sounds, tracers, puffs, explosions, URP-safe materials.
    public static class Effects
    {
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static Material lineMat;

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

        public static void Tracer(Vector3 a, Vector3 b)
        {
            var go = new GameObject("Tracer");
            var lr = go.AddComponent<LineRenderer>();
            if (!lineMat) lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default")) { color = new Color(1f, .88f, .5f) };
            lr.sharedMaterial = lineMat; lr.positionCount = 2; lr.SetPosition(0, a); lr.SetPosition(1, b);
            lr.startWidth = lr.endWidth = .04f; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, .06f);
        }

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
