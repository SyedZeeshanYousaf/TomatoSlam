using UnityEngine;

namespace TomatoSlam
{
    public enum Team
    {
        Blue = 0,
        Yellow = 1
    }

    public static class TeamInfo
    {
        public static readonly Color BlueColor = new Color(0.18f, 0.44f, 0.86f);
        public static readonly Color YellowColor = new Color(0.95f, 0.72f, 0.02f);

        public static Color GetColor(Team team) => team == Team.Blue ? BlueColor : YellowColor;

        /// <summary>Lighter version of the team colour, readable on dark UI panels.</summary>
        public static Color GetLabelColor(Team team) =>
            team == Team.Blue ? new Color(0.74f, 0.83f, 1f) : new Color(1f, 0.89f, 0.54f);

        public static string GetName(Team team) => team == Team.Blue ? "BLUE" : "YELLOW";

        public static Team Opponent(Team team) => team == Team.Blue ? Team.Yellow : Team.Blue;
    }
}
