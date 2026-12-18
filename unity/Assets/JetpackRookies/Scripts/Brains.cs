using UnityEngine;
using UnityEngine.InputSystem;

namespace JetpackRookies
{
    /// Keyboard + mouse, gamepad and touch input for the player (Input System package).
    /// Touch: left half = move stick, right half = drag to aim, on-screen buttons from HUD for fire / jet / grenade.
    [RequireComponent(typeof(Soldier))]
    public class PlayerBrain : MonoBehaviour
    {
        public float mouseSens = .12f, touchSens = .18f, padSens = 160f;
        public static bool TouchFire, TouchJet, TouchNade;
        Soldier s; float yaw, pitch;
        int moveId = -1, lookId = -1; Vector2 moveStart, lookLast, touchMove;

        void Awake() { s = GetComponent<Soldier>(); s.isPlayer = true; s.brain = Read; }
        void OnEnable() { yaw = transform.eulerAngles.y; }

        SoldierInput Read()
        {
            var i = new SoldierInput();
            var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                mv.x = (kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0);
                mv.y = (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0);
                i.jet |= kb.spaceKey.isPressed; i.reload |= kb.rKey.wasPressedThisFrame; i.grenade |= kb.gKey.wasPressedThisFrame;
            }
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                var d = mouse.delta.ReadValue(); yaw += d.x * mouseSens; pitch += d.y * mouseSens;
                i.fire |= mouse.leftButton.isPressed;
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Touchscreen.current == null) Cursor.lockState = CursorLockMode.Locked;
            if (pad != null)
            {
                mv += pad.leftStick.ReadValue(); var r = pad.rightStick.ReadValue();
                yaw += r.x * padSens * Time.deltaTime; pitch += r.y * padSens * Time.deltaTime;
                i.fire |= pad.rightTrigger.isPressed; i.jet |= pad.leftTrigger.isPressed || pad.buttonSouth.isPressed;
                i.grenade |= pad.rightShoulder.wasPressedThisFrame; i.reload |= pad.buttonWest.wasPressedThisFrame;
            }
            ReadTouch();
            mv += touchMove;
            if (HUD.ReloadTap) { i.reload = true; HUD.ReloadTap = false; }
            i.fire |= TouchFire; i.jet |= TouchJet; if (TouchNade) { i.grenade = true; TouchNade = false; }
            pitch = Mathf.Clamp(pitch, -70, 70);
            i.move = Vector2.ClampMagnitude(mv, 1); i.yaw = yaw; i.pitch = pitch;
            return i;
        }

        void ReadTouch()
        {
            var ts = Touchscreen.current; touchMove = Vector2.zero;
            if (ts == null) return;
            bool moveSeen = false, lookSeen = false;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                int id = t.touchId.ReadValue(); Vector2 p = t.position.ReadValue();
                if (HUD.OverButton(p)) { if (HUD.IsFireButton(p)) { var d = t.delta.ReadValue(); yaw += d.x * touchSens; pitch += d.y * touchSens; } continue; }
                if (id == moveId || (moveId < 0 && p.x < Screen.width * .45f && id != lookId))
                {
                    if (moveId < 0) { moveId = id; moveStart = p; }
                    touchMove = Vector2.ClampMagnitude((p - moveStart) / (Screen.height * .12f), 1); moveSeen = true;
                }
                else if (id == lookId || lookId < 0)
                {
                    if (lookId < 0) { lookId = id; lookLast = p; }
                    var d = p - lookLast; yaw += d.x * touchSens; pitch += d.y * touchSens; lookLast = p; lookSeen = true;
                }
            }
            if (!moveSeen) moveId = -1; if (!lookSeen) lookId = -1;
        }
    }

    /// Simple bot: picks the nearest visible enemy, keeps its weapon's preferred range, strafes, jetpacks up to targets,
    /// stops at cliff edges and flies back towards the middle if it falls.
    [RequireComponent(typeof(Soldier))]
    public class BotBrain : MonoBehaviour
    {
        [Range(0, 1)] public float skill = .5f;
        Soldier s, target; float think, strafe = 1, yaw, pitch, react, jetT; Vector3 wander;

        void Awake() { s = GetComponent<Soldier>(); s.brain = Read; }
        void OnEnable() { yaw = transform.eulerAngles.y; wander = transform.position; }

        SoldierInput Read()
        {
            var i = new SoldierInput();
            think -= Time.deltaTime; react -= Time.deltaTime;
            if (think <= 0)
            {
                think = Random.Range(.2f, .35f); if (Random.value < .25f) strafe = -strafe;
                Soldier best = null; float bd = 80;
                foreach (var o in GameManager.I.Soldiers)
                    if (!o.Dead && o.gameObject.activeSelf && s.IsEnemy(o)) { float d = Vector3.Distance(o.transform.position, s.transform.position); if (d < bd && CanSee(o)) { bd = d; best = o; } }
                if (best != target) { target = best; react = Mathf.Lerp(.7f, .15f, skill); }
                if (!target && Vector3.Distance(wander, transform.position) < 2) wander = GameManager.I.RandomPoint();
            }
            Vector3 wish = Vector3.zero;
            if (target && !target.Dead)
            {
                Vector3 to = target.transform.position - transform.position; float hd = new Vector2(to.x, to.z).magnitude;
                float want = s.Weapon.id == WeaponId.Shotgun ? 5 : s.Weapon.id == WeaponId.SMG ? 9 : s.Weapon.id == WeaponId.Sniper ? 32 : 16;
                Vector3 dir = new Vector3(to.x, 0, to.z).normalized;
                if (hd > want + 3) wish += dir; else if (hd < want - 3) wish -= dir;
                wish += Vector3.Cross(Vector3.up, dir) * strafe * .85f;
                if (to.y > 2 && s.Fuel01 > .25f) i.jet = true;
                Vector3 aim = target.HeadPos - Vector3.up * .3f + target.Velocity * Mathf.Min(.35f, hd / 140f) - s.EyePos;
                float ty = Mathf.Atan2(aim.x, aim.z) * Mathf.Rad2Deg, tp = Mathf.Atan2(aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                float turn = Mathf.Lerp(3, 8, skill) * Time.deltaTime;
                yaw = Mathf.LerpAngle(yaw, ty, Mathf.Min(1, turn)); pitch = Mathf.Lerp(pitch, tp, Mathf.Min(1, turn));
                i.fire = react <= 0 && Mathf.Abs(Mathf.DeltaAngle(yaw, ty)) < 8 && hd < s.Weapon.range && Random.value < Mathf.Lerp(.5f, .95f, skill);
                i.grenade = s.Grenades > 0 && hd > 8 && hd < 22 && Random.value < Time.deltaTime * .07f;
            }
            else
            {
                Vector3 g = wander - transform.position; if (g.y > 1.2f && s.Fuel01 > .2f) i.jet = true; g.y = 0;
                if (g.sqrMagnitude > .5f) { wish = g.normalized; yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(g.x, g.z) * Mathf.Rad2Deg, 4 * Time.deltaTime); }
                pitch *= .9f;
            }
            // cliff edges: don't walk where there is no floor below
            if (s.Grounded && wish.sqrMagnitude > .01f && !Physics.Raycast(transform.position + wish.normalized * 1.8f + Vector3.up, Vector3.down, 10f)) { wish = Vector3.zero; strafe = -strafe; wander = GameManager.I.RandomPoint(); }
            // falling into the void: jet back towards the middle
            if (!s.Grounded && s.Velocity.y < 1 && !Physics.Raycast(transform.position, Vector3.down, 60f)) { i.jet = true; wish = (-transform.position).normalized; wish.y = 0; }
            if (s.Grounded && s.Fuel01 > .8f && Random.value < Time.deltaTime * .3f) jetT = .45f;
            if (jetT > 0) { jetT -= Time.deltaTime; i.jet = true; }
            var local = Quaternion.Euler(0, -yaw, 0) * wish;
            i.move = new Vector2(local.x, local.z); i.yaw = yaw; i.pitch = pitch;
            if (s.Mag == 0) i.reload = true;
            return i;
        }

        bool CanSee(Soldier o)
        {
            Vector3 a = s.EyePos, b = o.HeadPos;
            return !Physics.Linecast(a, b, out var hit, ~0, QueryTriggerInteraction.Ignore) || hit.collider.GetComponentInParent<Soldier>() == o;
        }
    }
}
