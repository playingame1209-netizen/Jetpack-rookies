using UnityEngine;

namespace JetpackRookies
{
    /// On the player: shows the chosen character (Rookie or Bolt Bot) and applies the equipped paint, blaster skin and flame.
    /// In the lobby the character cheers now and then.
    public class PlayerLook : MonoBehaviour
    {
        public GameObject rookie, robot;
        float cheerT;

        public bool remote;   // another player's character online: look comes from the network

        void Start() { if (!remote) Refresh(); }

        /// This device's own choices (Customize).
        public void Refresh()
        {
            if (remote) return;
            Apply(Profile.Character == "bot", Profile.Equipped("paint"), Profile.Equipped("blaster"), Profile.Equipped("flame"));
        }

        public void Apply(bool useBot, Item paintItem, Item blasterItem, Item flameItem)
        {
            bool bot = !rookie || (useBot && robot);
            if (rookie) rookie.SetActive(!bot);
            if (robot) robot.SetActive(bot);
            var paint = paintItem != null ? paintItem.color : new Color(.55f, .68f, .38f);
            var gun = blasterItem != null ? blasterItem.color : Color.white;
            bool rainbow = flameItem != null && flameItem.id == "f_rainbow";
            var flame = rainbow ? new Color(1f, .4f, .8f) : flameItem != null ? flameItem.color : new Color(1f, .55f, .15f);
            if (bot && robot) robot.GetComponent<BotRig>()?.SetLook(paint, gun, flame, rainbow);
            else if (rookie) rookie.GetComponent<RookieRig>()?.SetLook(paint, gun, flame, rainbow);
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
