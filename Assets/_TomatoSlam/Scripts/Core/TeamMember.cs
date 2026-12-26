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

        [Tooltip("Renderers tinted with the team colour (headband, wristbands). The shirt gets it too, see RednessHealth.SetCleanColor.")]
        [SerializeField] Renderer[] teamColorRenderers;

        [Tooltip("Single-mesh fighters: the bands are a slot of this palette.")]
        [SerializeField] PaletteRenderer palette;
        [SerializeField] int teamSlot = -1;

        MaterialPropertyBlock block;

        public Team Team => team;
        public string DisplayName => displayName;
        public bool IsHuman => isHuman;

        /// <summary>Packed avatar look (skin, hair, trousers, shoes), -1 = the default dummy. See PlayerProfile.</summary>
        public int Look { get; private set; } = -1;
        public Color TeamColor => TeamInfo.GetColor(team);

        public RednessHealth Health { get; private set; }
        public CharacterMotor Motor { get; private set; }
        public TomatoThrower Thrower { get; private set; }
        /// <summary>The red cap on this fighter's head (worn only by last match's top scorer).</summary>
        public RedCap Cap { get; private set; }
        public bool HasCap => Cap != null && Cap.Worn;

        public bool IsAlive => Health != null && !Health.IsOut;

        void Awake()
        {
            Health = GetComponent<RednessHealth>();
            Motor = GetComponent<CharacterMotor>();
            Thrower = GetComponent<TomatoThrower>();
            Cap = GetComponentInChildren<RedCap>(true);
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

        /// <summary>Changes only the team (shirt + bands), e.g. the fighter in the lobby.</summary>
        public void SetTeam(Team newTeam)
        {
            team = newTeam;
            ApplyTeamColor();
        }

        /// <summary>Dress this fighter in a player's look (skin, hair, trousers, shoes).</summary>
        public void SetLook(int look)
        {
            Look = look;
            var avatar = AvatarLook.On(this);
            if (avatar != null) avatar.Apply(look);
        }

        /// <summary>Editor/builder hook.</summary>
        public void SetTeamRenderers(Renderer[] renderers) => teamColorRenderers = renderers;

        /// <summary>Editor/builder hook for palette (single-mesh) fighters.</summary>
        public void ConfigurePalette(PaletteRenderer p, int slot)
        {
            palette = p;
            teamSlot = slot;
        }

        void ApplyTeamColor()
        {
            var health = Health != null ? Health : GetComponent<RednessHealth>();
            if (health != null) health.SetCleanColor(TeamInfo.GetShirtColor(team));
            if (palette != null && teamSlot >= 0) palette.SetColor(teamSlot, TeamColor);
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
