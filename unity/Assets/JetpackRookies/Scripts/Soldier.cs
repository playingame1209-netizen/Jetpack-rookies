using UnityEngine;

namespace JetpackRookies
{
    /// What a brain (player input or bot AI) asks the soldier to do this frame.
    public struct SoldierInput
    {
        public Vector2 move;      // x = strafe, y = forward, each -1..1
        public float yaw;         // degrees, world
        public float pitch;       // degrees, + looks up
        public bool jet, fire, grenade, reload, aim;
        public int slot;          // 1..4 = switch to that weapon, 0 = keep
    }

    public enum WeaponId { Rifle, SMG, Shotgun, Sniper }

    [System.Serializable]
    public class WeaponDef
    {
        public WeaponId id; public string name; public float damage, fireDelay, spread, range, reloadTime; public int pellets, magSize; public bool auto;
        public static WeaponDef Get(WeaponId id)
        {
            switch (id)
            {
                case WeaponId.SMG: return new WeaponDef { id = id, name = "SMG", damage = 10, fireDelay = .065f, spread = 2.2f, range = 60, reloadTime = 1.4f, pellets = 1, magSize = 40, auto = true };
                case WeaponId.Shotgun: return new WeaponDef { id = id, name = "Shotgun", damage = 11, fireDelay = .75f, spread = 5f, range = 30, reloadTime = 2f, pellets = 9, magSize = 6, auto = false };
                case WeaponId.Sniper: return new WeaponDef { id = id, name = "Sniper", damage = 95, fireDelay = 1.1f, spread = .1f, range = 250, reloadTime = 2.4f, pellets = 1, magSize = 5, auto = false };
                default: return new WeaponDef { id = WeaponId.Rifle, name = "Rifle", damage = 16, fireDelay = .1f, spread = 1f, range = 120, reloadTime = 1.6f, pellets = 1, magSize = 30, auto = true };
            }
        }
    }

    /// A jetpack soldier: movement, jetpack fuel, health, shooting and grenades. Used by the player and by bots.
    [RequireComponent(typeof(CharacterController))]
    public class Soldier : MonoBehaviour
    {
        [Header("Identity")]
        public string displayName = "Rookie";
        public int team;                 // 0 = free-for-all; same non-zero team = no friendly fire
        public bool isPlayer;

        [Header("Movement")]
        public float runSpeed = 7f, airControl = 3f, gravity = 24f, jetForce = 42f, maxRise = 9f;
        public float fuelSeconds = 2.6f, fuelRegenGround = 1.4f;

        [Header("Health")]
        public float maxHp = 100f;

        public float Hp { get; private set; }
        public float Fuel01 { get; private set; } = 1f;
        public bool Dead { get; private set; }
        public bool Grounded => Remote ? remoteGrounded : cc.isGrounded;
        public bool Jetting { get; private set; }
        public Vector3 Velocity => vel;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public WeaponDef Weapon { get; private set; }
        public int Mag { get; private set; }
        public bool Reloading => Remote ? remoteReload : reloadT > 0;
        public bool Aiming { get; private set; }
        public Transform muzzle;         // set by the character rig to the tip of the visible blaster
        public bool fullLoadout;         // the player carries all four weapons
        readonly int[] mags = new int[4];
        public int MagOf(WeaponId id) => id == Weapon.id ? Mag : mags[(int)id];
        public float HurtFlash { get; private set; }
        public float ShotFlash { get; private set; }
        public int Kills, Deaths, Grenades = 2;
        public Soldier LastHitBy { get; private set; }
        float lastHitTime;

        public System.Func<SoldierInput> brain;   // set by PlayerBrain / BotBrain

        // ---- online (set by NetSoldier; all null/false offline) ----
        public bool Remote;                                       // someone else's soldier: shown, not simulated here
        public System.Action<Vector3, Quaternion> OnTeleport;     // jump without smoothing on other screens
        public System.Func<Soldier, float, bool, Vector3, bool> NetHit;   // returns true when the hit was sent to the host
        public System.Action<Vector3, Vector3> NetShot, NetGrenade;
        public System.Action NetFell;
        public System.Action<Vector3, float> NetRespawn;          // host only: respawn through the network
        bool remoteGrounded, remoteReload; Vector3 lastPos;
        CharacterController cc;
        Vector3 vel;
        float fireT, reloadT;
        bool fireHeld, wasGrounded;

        public Vector3 EyePos => transform.position + Vector3.up * 1.9f;
        public Vector3 HeadPos => transform.position + Vector3.up * 2.1f;
        public Vector3 AimDir => Quaternion.Euler(-Pitch, Yaw, 0) * Vector3.forward;

        void Awake() { cc = GetComponent<CharacterController>(); Hp = maxHp; SetWeapon(WeaponId.Rifle); }

        public void SetWeapon(WeaponId id) { Weapon = WeaponDef.Get(id); Mag = Weapon.magSize; reloadT = 0; for (int k = 0; k < 4; k++) mags[k] = WeaponDef.Get((WeaponId)k).magSize; }

        /// Weapon slots: keeps each gun's ammo when you swap.
        public void SwitchTo(WeaponId id)
        {
            if (Weapon != null && Weapon.id == id) return;
            if (Weapon != null) mags[(int)Weapon.id] = Mag;
            Weapon = WeaponDef.Get(id); Mag = mags[(int)id]; reloadT = 0; fireT = .25f;
            if (isPlayer) Effects.Play("kweapon_change", transform.position, .5f);
        }

        public void Respawn(Vector3 pos, float yaw)
        {
            cc.enabled = false; transform.position = pos; transform.rotation = Quaternion.Euler(0, yaw, 0);
            OnTeleport?.Invoke(pos, transform.rotation);
            cc.enabled = true; SetVisible(true);
            vel = Vector3.zero; Hp = maxHp; Fuel01 = 1; Dead = false; Yaw = yaw; Pitch = 0; Grenades = 2; LastHitBy = null;
            SetWeapon(isPlayer ? WeaponId.Rifle : (WeaponId)Random.Range(0, 4)); fullLoadout = isPlayer;
            gameObject.SetActive(true);
        }

        /// Spawn: through the network when online, directly offline.
        public void RespawnAt(Vector3 pos, float yaw) { if (NetRespawn != null) NetRespawn(pos, yaw); else Respawn(pos, yaw); }

        void SetVisible(bool v) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = v; }

        // ---- remote copies: state comes from the network ----
        public void SetRemoteState(float yaw, float pitch, bool grounded, bool jetting, bool aiming, bool reloading)
        { Yaw = yaw; Pitch = pitch; remoteGrounded = grounded; Jetting = jetting; Aiming = aiming; remoteReload = reloading; }
        public void SetRemoteWeapon(WeaponId id) { if (Weapon == null || Weapon.id != id) Weapon = WeaponDef.Get(id); }
        public void RemoteShot(Vector3 from, Vector3 to, WeaponId w)
        {
            ShotFlash = .05f; Effects.Tracer(from, to); Effects.Muzzle(from, (to - from).normalized, false);
            if (w == WeaponId.Shotgun) for (int i = 0; i < 4; i++) Effects.Tracer(from, to + Random.insideUnitSphere * Vector3.Distance(from, to) * .06f);
            Effects.Play(w == WeaponId.SMG ? "smg" : w == WeaponId.Shotgun ? "shotgun" : w == WeaponId.Sniper ? "sniper" : "rifle", transform.position, .45f);
        }
        public void ApplyServerStats(float hp, int kills, int deaths)
        {
            if (hp < Hp - .5f) { HurtFlash = .25f; if (isPlayer) Effects.Play("hit", transform.position, .5f); }
            Hp = hp; Kills = kills; Deaths = deaths;
        }
        public void ApplyDead(bool dead)
        {
            if (dead && !Dead) { Dead = true; Effects.Puff(transform.position + Vector3.up, Color.white, 14); SetVisible(false); if (cc) cc.enabled = false; }
            else if (!dead && Dead) { Dead = false; Hp = maxHp; SetVisible(true); if (cc) cc.enabled = true; }
        }
        /// Host: bring back to life before the owner moves it to the spawn point.
        public void ServerRevive() { Hp = maxHp; Dead = false; LastHitBy = null; SetVisible(true); if (cc) cc.enabled = true; }
        public void ServerFell() { if (!Dead) Die(LastHitBy != null && Time.time - lastHitTime < 6 ? LastHitBy : null, "Fell"); }

        void Update()
        {
            HurtFlash = Mathf.Max(0, HurtFlash - Time.deltaTime); ShotFlash = Mathf.Max(0, ShotFlash - Time.deltaTime);
            if (Remote)
            {
                // velocity from the smoothed network position, for the run / jump animations
                if (Time.deltaTime > 0) vel = Vector3.Lerp(vel, (transform.position - lastPos) / Time.deltaTime, .35f);
                lastPos = transform.position; return;
            }
            if (Dead || brain == null) return;
            var inp = brain();
            Aiming = inp.aim;
            if (inp.slot >= 1 && inp.slot <= 4 && fullLoadout) SwitchTo((WeaponId)(inp.slot - 1));
            Yaw = inp.yaw; Pitch = Mathf.Clamp(inp.pitch, -70, 70);
            transform.rotation = Quaternion.Euler(0, Yaw, 0);

            // movement
            Vector3 wish = transform.right * inp.move.x + transform.forward * inp.move.y;
            if (wish.sqrMagnitude > 1) wish.Normalize();
            float k = Grounded ? 14f : airControl;
            float spd = runSpeed * (Aiming ? .7f : 1f);
            vel.x = Mathf.Lerp(vel.x, wish.x * spd, Mathf.Min(1, k * Time.deltaTime));
            vel.z = Mathf.Lerp(vel.z, wish.z * spd, Mathf.Min(1, k * Time.deltaTime));
            Jetting = inp.jet && Fuel01 > 0;
            if (Jetting) { vel.y += jetForce * Time.deltaTime; Fuel01 = Mathf.Max(0, Fuel01 - Time.deltaTime / fuelSeconds); }
            else if (Grounded) Fuel01 = Mathf.Min(1, Fuel01 + Time.deltaTime / fuelRegenGround);
            else Fuel01 = Mathf.Min(1, Fuel01 + Time.deltaTime * .06f);
            vel.y = Mathf.Min(maxRise, vel.y - gravity * Time.deltaTime);
            if (Grounded && vel.y < 0 && !Jetting) vel.y = -2f;
            float fallSpeed = vel.y;
            cc.Move(vel * Time.deltaTime);
            if (cc.isGrounded && !wasGrounded && fallSpeed < -9f) Effects.Play("kland", transform.position, isPlayer ? .6f : .25f);
            wasGrounded = cc.isGrounded;
            if (transform.position.y < -40)
            {
                if (Net.IsClientOnly) NetFell?.Invoke();   // the host decides the KO
                else Die(LastHitBy != null && Time.time - lastHitTime < 6 ? LastHitBy : null, "Fell");
            }

            // weapon
            fireT -= Time.deltaTime;
            if (reloadT > 0) { reloadT -= Time.deltaTime; if (reloadT <= 0) Mag = Weapon.magSize; }
            if (inp.reload && Mag < Weapon.magSize && reloadT <= 0) reloadT = Weapon.reloadTime;
            if (inp.fire && (Weapon.auto || !fireHeld)) TryFire();
            fireHeld = inp.fire;
            if (inp.grenade && Grenades > 0) ThrowGrenade();
        }

        void TryFire()
        {
            if (fireT > 0 || reloadT > 0) return;
            if (Mag <= 0) { reloadT = Weapon.reloadTime; return; }
            Mag--; fireT = Weapon.fireDelay; ShotFlash = .05f;
            Vector3 origin = isPlayer && Camera.main ? Camera.main.transform.position : EyePos;
            Vector3 baseDir = isPlayer && Camera.main ? Camera.main.transform.forward : AimDir;
            Vector3 mz = muzzle && muzzle.gameObject.activeInHierarchy ? muzzle.position : EyePos + transform.right * .3f + AimDir * .8f;
            float spread = Weapon.spread * (Aiming ? .35f : 1f) * (Grounded ? 1f : 1.3f);
            bool hitSomeone = false, headHit = false;
            for (int i = 0; i < Weapon.pellets; i++)
            {
                Vector3 dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0) * baseDir;
                Vector3 end = origin + dir * Weapon.range;
                if (Physics.Raycast(origin + dir * .5f, dir, out var hit, Weapon.range, ~0, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var target = hit.collider.GetComponentInParent<Soldier>();
                    if (target == this) { end = origin + dir * Weapon.range; }
                    else if (target)
                    {
                        bool head = hit.point.y > target.transform.position.y + 1.75f;
                        float dmg = Weapon.damage * (head ? 1.8f : 1f) * (Weapon.id == WeaponId.Shotgun && hit.distance > 15 ? .5f : 1f);
                        if (IsEnemy(target) && !target.Dead) { hitSomeone = true; headHit |= head; }
                        if (NetHit != null && NetHit(target, dmg, head, dir * 2f)) { if (isPlayer && IsEnemy(target) && !target.Dead) GameManager.I?.OnPlayerHit(target, dmg, head); }
                        else target.TakeDamage(dmg, this, Weapon.name, head, dir * 2f);
                        Effects.Impact(hit.point, hit.normal, true);
                    }
                    else Effects.Impact(hit.point, hit.normal, false);
                }
                Effects.Tracer(mz, end, isPlayer);
                if (i == 0) NetShot?.Invoke(mz, end);
            }
            Effects.Muzzle(mz, baseDir, isPlayer);
            if (isPlayer)
            {
                CameraRig.Kick(Weapon.id == WeaponId.Sniper ? 3.2f : Weapon.id == WeaponId.Shotgun ? 2.6f : Weapon.id == WeaponId.SMG ? .45f : .7f);
                if (hitSomeone) HUD.I?.HitMarker(headHit);
            }
            Effects.Play(Weapon.id == WeaponId.SMG ? "smg" : Weapon.id == WeaponId.Shotgun ? "shotgun" : Weapon.id == WeaponId.Sniper ? "sniper" : "rifle", transform.position, isPlayer ? .8f : .45f);
        }

        void ThrowGrenade()
        {
            Grenades--;
            var pos = EyePos + AimDir * .8f; var v = AimDir * 16f + Vector3.up * 4f + vel * .5f;
            SpawnGrenade(pos, v); NetGrenade?.Invoke(pos, v);
        }

        /// The grenade flies on every screen; only the host's copy does damage (see Effects.Explode).
        public void SpawnGrenade(Vector3 pos, Vector3 v)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Grenade"; g.transform.localScale = Vector3.one * .3f; g.transform.position = pos;
            var rb = g.AddComponent<Rigidbody>(); rb.linearVelocity = v;
            g.AddComponent<Grenade>().owner = this;
            Effects.Tint(g, new Color(.25f, .35f, .12f));
        }

        /// Jump pads: replace the velocity (keeps some horizontal speed).
        public void Launch(Vector3 v) { vel = new Vector3(vel.x * .5f + v.x, v.y, vel.z * .5f + v.z); }

        public bool IsEnemy(Soldier o) => o != this && (team == 0 || o.team != team);

        public void TakeDamage(float dmg, Soldier from, string weapon, bool head, Vector3 push)
        {
            if (Dead || Net.IsClientOnly) return;   // online, only the host applies damage
            if (from != null && from != this && !from.IsEnemy(this)) return;
            Hp -= dmg; HurtFlash = .25f; vel += push;
            if (from != null && from != this) { LastHitBy = from; lastHitTime = Time.time; }
            if (from != null && from.isPlayer && from != this) GameManager.I?.OnPlayerHit(this, dmg, head);
            if (isPlayer) Effects.Play("hit", transform.position, .5f);
            if (Hp <= 0) Die(from, weapon, head);
        }

        void Die(Soldier from, string weapon, bool head = false)
        {
            if (Dead) return;
            Dead = true; Hp = 0; Deaths++;
            var killer = from != null && from != this ? from : (LastHitBy != null && Time.time - lastHitTime < 6 ? LastHitBy : null);
            if (killer) killer.Kills++;
            Effects.Puff(transform.position + Vector3.up, Color.white, 14);
            SetVisible(false); cc.enabled = false;
            GameManager.I?.OnKill(killer, this, weapon, head);
        }
    }
}
