using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    /// <summary>
    /// Floating pin that faces the camera at a constant screen size: unit badge (green shield over a squad), order
    /// target, objective, alert (red "!"), and the task pins for Home, Matchday and Away. The pivot is the pin's tip.
    /// </summary>
    [RequireComponent(typeof(WorldUIFacing))]
    public sealed class WorldUIPin : WorldUIElement
    {
        public enum Kind { UnitBadge, Target, Objective, Alert, TaskHome, TaskMatchday, TaskAway, Custom }

        public Kind kind = Kind.UnitBadge;
        public WorldUITeam team = WorldUITeam.Police;
        [Tooltip("Custom kind only: atlas icon name and colour.")]
        public string customIcon = "icon_star";
        public Color customColour = Color.white;
        [Tooltip("Pulses (alerts and active tasks).")]
        public bool pulse;

        public static readonly Color MatchdayGold = new Color(1f, 0.76f, 0.16f);

        public void Set(Kind k) { kind = k; Rebuild(); }

        void Resolve(out string body, out string icon, out Color colour, out Color iconColour)
        {
            body = "pin_drop"; iconColour = Color.white;
            switch (kind)
            {
                case Kind.UnitBadge: body = "badge_shield"; icon = "icon_shield"; colour = WorldUIStyle.Of(team); iconColour = new Color(0.05f, 0.08f, 0.06f); break;
                case Kind.Target: icon = "icon_check"; colour = WorldUIStyle.Police; break;
                case Kind.Objective: icon = "icon_flag"; colour = WorldUIStyle.Police; break;
                case Kind.Alert: icon = "icon_alert"; colour = WorldUIStyle.Alert; break;
                case Kind.TaskHome: icon = "icon_home"; colour = WorldUIStyle.Home; break;
                case Kind.TaskMatchday: icon = "icon_matchday"; colour = MatchdayGold; iconColour = new Color(0.12f, 0.1f, 0.05f); break;
                case Kind.TaskAway: icon = "icon_away"; colour = WorldUIStyle.Rival; break;
                default: icon = customIcon; colour = customColour; break;
            }
        }

        protected override void Build(WorldUIMesh m)
        {
            Resolve(out var body, out var icon, out var colour, out var iconColour);
            m.pulse = pulse || kind == Kind.Alert ? 1 : 0;
            float aspect = atlas.Aspect(body);
            bool shield = body == "badge_shield";
            // pivot at the tip: fractions measured from the atlas shapes (see ui_atlas.py)
            float tip = shield ? 0.083f : 0.108f;
            float iconY = shield ? 0.46f : 0.512f, iconSize = shield ? 0.5f : 0.46f;
            var bodyRect = new Rect(-aspect * 0.5f, -tip, aspect, 1f);
            // soft dark halo behind the pin so it reads over bright pavements
            m.QuadXY(new Rect(-0.62f, -0.2f, 1.24f, 1.3f), 0.01f, atlas.UV("disc_soft"), new Color(0, 0, 0, 0.35f));
            m.QuadXY(bodyRect, 0f, atlas.UV(body), colour);
            m.QuadXY(new Rect(-iconSize * 0.5f, iconY - iconSize * 0.5f, iconSize, iconSize), -0.01f, atlas.UV(icon), iconColour);
        }
    }
}
