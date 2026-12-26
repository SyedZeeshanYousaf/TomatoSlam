using UnityEngine;

namespace TomatoSlam
{
    public enum Team
    {
        Blue = 0,
        White = 1
    }

    public static class TeamInfo
    {
        public static readonly Color BlueColor = new Color(0.18f, 0.44f, 0.86f);
        public static readonly Color WhiteColor = new Color(0.97f, 0.96f, 0.93f);

        public static Color GetColor(Team team) => team == Team.Blue ? BlueColor : WhiteColor;

        /// <summary>Clean shirt colour of the team (tomato hits turn it red). A little lighter than the UI blue so the red shows.</summary>
        public static Color GetShirtColor(Team team) => team == Team.Blue ? new Color(0.27f, 0.54f, 0.95f) : WhiteColor;

        /// <summary>Lighter version of the team colour, readable on dark UI panels.</summary>
        public static Color GetLabelColor(Team team) =>
            team == Team.Blue ? new Color(0.74f, 0.83f, 1f) : new Color(1f, 0.98f, 0.94f);

        public static string GetName(Team team) => team == Team.Blue ? "BLUE" : "WHITE";

        public static Team Opponent(Team team) => team == Team.Blue ? Team.White : Team.Blue;
    }
}
