using UnityEngine;

namespace HooliganManager.NewCity.UI
{
    public enum WorldUITeam { Police, Home, Rival, Neutral, Alert, Objective, Steward }

    public enum WorldUICommand { Move, Contain, Secure, Arrest, Disperse, Retreat, Block, Support, Patrol, Regroup }

    /// <summary>Colours and icons of the world UI, read from the client references (police_ref_1..6).</summary>
    public static class WorldUIStyle
    {
        public static readonly Color Police = new Color(0.36f, 1f, 0.32f);      // green selection / own units
        public static readonly Color Home = new Color(1f, 0.24f, 0.2f);         // home crowd red
        public static readonly Color Rival = new Color(1f, 0.33f, 0.27f);        // 25 Dec: rivals are red everywhere (outline, minimap, tutorial text); blue is police
        public static readonly Color Neutral = new Color(0.92f, 0.94f, 0.96f);
        public static readonly Color Alert = new Color(1f, 0.16f, 0.12f);
        public static readonly Color Amber = new Color(1f, 0.68f, 0.1f);
        public static readonly Color Steward = new Color(1f, 0.55f, 0.12f);
        public static readonly Color PlateFill = new Color(0.05f, 0.07f, 0.09f, 0.86f);
        public static readonly Color MeterOff = new Color(0.25f, 0.27f, 0.3f, 0.75f);

        public static Color Of(WorldUITeam t)
        {
            switch (t)
            {
                case WorldUITeam.Police: return Police;
                case WorldUITeam.Home: return Home;
                case WorldUITeam.Rival: return Rival;
                case WorldUITeam.Alert: return Alert;
                case WorldUITeam.Objective: return Police;
                case WorldUITeam.Steward: return Steward;
                default: return Neutral;
            }
        }

        /// <summary>Tension 0..1 to green, amber, red.</summary>
        public static Color Heat(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? Color.Lerp(Police, Amber, t * 2f) : Color.Lerp(Amber, Alert, (t - 0.5f) * 2f);
        }

        public static Color CommandColour(WorldUICommand c)
        {
            switch (c)
            {
                case WorldUICommand.Move: return new Color(0.16f, 0.58f, 0.2f);
                case WorldUICommand.Contain: return new Color(0.68f, 0.14f, 0.12f);
                case WorldUICommand.Secure: return new Color(0.74f, 0.58f, 0.08f);
                case WorldUICommand.Arrest:
                case WorldUICommand.Patrol: return new Color(0.14f, 0.34f, 0.76f);
                case WorldUICommand.Disperse:
                case WorldUICommand.Regroup: return new Color(0.44f, 0.24f, 0.7f);
                case WorldUICommand.Block: return new Color(0.78f, 0.36f, 0.08f);
                case WorldUICommand.Support: return new Color(0.1f, 0.5f, 0.56f);
                default: return new Color(0.28f, 0.3f, 0.33f);
            }
        }

        public static string CommandIcon(WorldUICommand c)
        {
            switch (c)
            {
                case WorldUICommand.Move: return "icon_move";
                case WorldUICommand.Contain: return "icon_cross";
                case WorldUICommand.Secure: return "icon_shield";
                case WorldUICommand.Arrest: return "icon_arrest";
                case WorldUICommand.Disperse: return "icon_disperse";
                case WorldUICommand.Block: return "icon_block";
                case WorldUICommand.Support: return "icon_van";
                case WorldUICommand.Patrol: return "icon_patrol";
                case WorldUICommand.Regroup: return "icon_people";
                default: return "icon_retreat";
            }
        }
    }
}
