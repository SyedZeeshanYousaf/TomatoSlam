using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Identity of a fighter: team, display name and whether a human controls it.
    /// Also caches the other fighter components so systems can reach them quickly.
    /// </summary>
    [DisallowMultipleComponent]
    public class TeamMember : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] Team team = Team.Blue;
        [SerializeField] string displayName = "Player";
        [SerializeField] bool isHuman;

        [Tooltip("Renderers tinted with the team colour (headband, wristbands). Shirts stay white so the red shows.")]
        [SerializeField] Renderer[] teamColorRenderers;

        MaterialPropertyBlock block;

        public Team Team => team;
        public string DisplayName => displayName;
        public bool IsHuman => isHuman;
        public Color TeamColor => TeamInfo.GetColor(team);

        public RednessHealth Health { get; private set; }
        public CharacterMotor Motor { get; private set; }
        public TomatoThrower Thrower { get; private set; }

        public bool IsAlive => Health != null && !Health.IsOut;

        void Awake()
        {
            Health = GetComponent<RednessHealth>();
            Motor = GetComponent<CharacterMotor>();
            Thrower = GetComponent<TomatoThrower>();
            ApplyTeamColor();
        }

        public void Setup(Team newTeam, string newName, bool human)
        {
            team = newTeam;
            displayName = newName;
            isHuman = human;
            gameObject.name = $"{TeamInfo.GetName(newTeam)}_{newName}";
            ApplyTeamColor();
        }

        /// <summary>Editor/builder hook.</summary>
        public void SetTeamRenderers(Renderer[] renderers) => teamColorRenderers = renderers;

        void ApplyTeamColor()
        {
            if (teamColorRenderers == null) return;
            if (block == null) block = new MaterialPropertyBlock();

            foreach (var r in teamColorRenderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, TeamColor);
                r.SetPropertyBlock(block);
            }
        }
    }
}
