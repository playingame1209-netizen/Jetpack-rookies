using UnityEngine;

namespace JetpackRookies
{
    /// On the player: shows the chosen character (Rookie or Bolt Bot) and applies the equipped paint, blaster skin and flame.
    /// In the lobby the character cheers now and then.
    public class PlayerLook : MonoBehaviour
    {
        public GameObject rookie, robot;
        float cheerT;

        void Start() => Refresh();

        public void Refresh()
        {
            bool bot = !rookie || (Profile.Character == "bot" && robot);
            if (rookie) rookie.SetActive(!bot);
            if (robot) robot.SetActive(bot);
            var paint = Profile.Equipped("paint").color; var gun = Profile.Equipped("blaster").color;
            var fl = Profile.Equipped("flame"); var flame = Profile.RainbowFlame ? new Color(1f, .4f, .8f) : fl.color;
            if (bot && robot) robot.GetComponent<BotRig>()?.SetLook(paint, gun, flame, Profile.RainbowFlame);
            else if (rookie) rookie.GetComponent<RookieRig>()?.SetLook(paint, gun, flame, Profile.RainbowFlame);
        }

        void Update()
        {
            var rr = rookie && rookie.activeSelf ? rookie.GetComponent<RookieRig>() : null; if (!rr) return;
            var gm = GameManager.I;
            if (gm && gm.InLobby) { cheerT += Time.deltaTime; rr.victory = cheerT % 8f > 6.4f; }
            else rr.victory = gm && gm.Over;
        }
    }
}
