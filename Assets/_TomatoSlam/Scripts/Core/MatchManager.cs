using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TomatoSlam
{
    public enum MatchState
    {
        Countdown,
        Playing,
        RoundOver,
        MatchOver
    }

    /// <summary>
    /// Spawns both teams and runs the rules: best-of-three rounds; a team loses a round when every
    /// member's clothes are fully red. If the timer runs out, more players left wins, then cleaner shirts.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MatchManager : MonoBehaviour
    {
        public static MatchManager Instance { get; private set; }

        [Header("Setup")]
        [SerializeField] TeamMember fighterPrefab;
        [SerializeField] Transform[] blueSpawns;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("yellowSpawns")] Transform[] whiteSpawns;
        [SerializeField, Range(1, 8)] int playersPerTeam = 4;

        [Header("Rules")]
        [Tooltip("Seconds per round. 0 = no time limit: a round ends when one whole team is out.")]
        [SerializeField, Min(0f)] float roundDuration = 0f;
        [SerializeField] int roundsToWin = 2;
        [SerializeField] float countdownDuration = 3f;
        [SerializeField] float roundEndDelay = 4f;

        [Header("Scenes")]
        [SerializeField] string menuSceneName = "GameLobby";

        [Header("Names")]
        [SerializeField] string[] blueNames = { "Carlos", "Ana", "Marco", "Sofia", "Pablo", "Lucia", "Mateo", "Irene" };
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("yellowNames")] string[] whiteNames = { "Luca", "Elena", "Diego", "Carmen", "Javier", "Rosa", "Hugo", "Nerea" };

        readonly List<TeamMember> fighters = new List<TeamMember>();
        readonly Dictionary<TeamMember, int> spawnSlot = new Dictionary<TeamMember, int>();
        OverShoulderCamera cam;
        int blueWins;
        int whiteWins;

        public IReadOnlyList<TeamMember> Fighters => fighters;
        public TeamMember LocalPlayer { get; private set; }
        public MatchState State { get; private set; } = MatchState.Countdown;
        public float TimeLeft { get; private set; }
        public float CountdownLeft { get; private set; }
        public int Round { get; private set; }
        public int PlayersPerTeam => playersPerTeam;
        public int RoundsToWin => roundsToWin;
        public Team? LastRoundWinner { get; private set; }
        public Team? MatchWinner { get; private set; }

        public int Wins(Team team) => team == Team.Blue ? blueWins : whiteWins;

        /// <summary>(victim, attacker or null)</summary>
        public event Action<TeamMember, TeamMember> Elimination;
        public event Action<MatchState> StateChanged;

        /// <summary>Editor/builder hook.</summary>
        public void Configure(TeamMember prefab, Transform[] blue, Transform[] white)
        {
            fighterPrefab = prefab;
            blueSpawns = blue;
            whiteSpawns = white;
        }

        void Awake() => Instance = this;

        /// <summary>Settings > Vibration: the phone buzzes when a tomato hits MY fighter.</summary>
        void BuzzWhenIAmHit(RednessHealth victim, TeamMember attacker)
        {
            if (victim != null && LocalPlayer != null && victim.gameObject == LocalPlayer.gameObject) Haptics.Buzz();
        }

        void OnDestroy()
        {
            RednessHealth.AnyHit -= BuzzWhenIAmHit;
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            RednessHealth.AnyHit += BuzzWhenIAmHit;
            cam = FindFirstObjectByType<OverShoulderCamera>();
            MatchStats.Reset();

            SpawnFighters();
            StartCoroutine(MatchLoop());
        }

        /// <summary>The fighter this machine controls (host or client).</summary>
        public void SetLocalPlayer(TeamMember f)
        {
            if (LocalPlayer == f) return;
            LocalPlayer = f;
            if (cam == null) cam = FindFirstObjectByType<OverShoulderCamera>();
            if (cam != null && f != null) cam.SetTarget(f.transform, true);
        }

        void SpawnFighters()
        {
            if (fighterPrefab == null)
            {
                Debug.LogError("[Tomato Slam] MatchManager has no fighter prefab. Run Tomato Slam > Build Everything.");
                return;
            }

            for (int t = 0; t < 2; t++)
            {
                Team team = (Team)t;
                Transform[] spawns = team == Team.Blue ? blueSpawns : whiteSpawns;
                string[] names = team == Team.Blue ? blueNames : whiteNames;

                for (int i = 0; i < playersPerTeam; i++)
                {
                    GetSpawn(spawns, i, out Vector3 pos, out Quaternion rot);
                    TeamMember fighter = Instantiate(fighterPrefab, pos, rot);
                    bool human = team == GameSettings.PlayerTeam && i == 0;
                    string fighterName = human ? PlayerProfile.Name
                        : i < names.Length ? names[i] : $"{TeamInfo.GetName(team)} {i + 1}";
                    fighter.Setup(team, fighterName, human);
                    fighter.SetLook(human ? PlayerProfile.Look : PlayerProfile.RandomLook());

                    var pc = fighter.GetComponent<PlayerController>();
                    if (pc != null) pc.enabled = human;
                    var bot = fighter.GetComponent<BotBrain>();
                    if (bot != null) bot.enabled = !human;

                    if (fighter.Health != null) fighter.Health.Eliminated += OnFighterEliminated;

                    fighters.Add(fighter);
                    spawnSlot[fighter] = i;
                    if (human) LocalPlayer = fighter;
                }
            }
        }

        static void GetSpawn(Transform[] spawns, int index, out Vector3 position, out Quaternion rotation)
        {
            if (spawns == null || spawns.Length == 0)
            {
                position = Vector3.zero;
                rotation = Quaternion.identity;
                return;
            }

            Transform s = spawns[index % spawns.Length];
            int lap = index / spawns.Length;
            position = s.position + s.right * (lap * 1.2f) - s.forward * (lap * 1.2f);
            rotation = s.rotation;
        }

        IEnumerator MatchLoop()
        {
            while (true)
            {
                Round++;
                ResetRound();
                SetControls(false);
                TimeLeft = roundDuration;
                CountdownLeft = countdownDuration;
                SetState(MatchState.Countdown);

                while (CountdownLeft > 0f)
                {
                    CountdownLeft -= Time.deltaTime;
                    yield return null;
                }
                CountdownLeft = 0f;

                SetControls(true);
                SetState(MatchState.Playing);

                while ((roundDuration <= 0f || TimeLeft > 0f) && AliveCount(Team.Blue) > 0 && AliveCount(Team.White) > 0)
                {
                    TimeLeft = Mathf.Max(0f, TimeLeft - Time.deltaTime);
                    yield return null;
                }

                SetControls(false);
                CapKeeper.SaveTopScorer(fighters);   // top scorer so far wears the red cap from the next round
                LastRoundWinner = DecideRoundWinner();
                if (LastRoundWinner == Team.Blue) blueWins++;
                else if (LastRoundWinner == Team.White) whiteWins++;

                if (blueWins >= roundsToWin || whiteWins >= roundsToWin)
                {
                    MatchWinner = blueWins >= roundsToWin ? Team.Blue : Team.White;
                    SetState(MatchState.MatchOver);
                    yield break;
                }

                SetState(MatchState.RoundOver);
                yield return new WaitForSeconds(roundEndDelay);
            }
        }

        Team? DecideRoundWinner()
        {
            int blue = AliveCount(Team.Blue);
            int white = AliveCount(Team.White);

            if (blue == 0 && white == 0) return null;
            if (blue == 0) return Team.White;
            if (white == 0) return Team.Blue;
            if (blue != white) return blue > white ? Team.Blue : Team.White;

            float blueRed = AverageRedness(Team.Blue);
            float whiteRed = AverageRedness(Team.White);
            if (Mathf.Abs(blueRed - whiteRed) < 0.001f) return null;
            return blueRed < whiteRed ? Team.Blue : Team.White;
        }

        void ResetRound()
        {
            CapKeeper.Apply(fighters);   // last match's top scorer wears the red cap
            SplatFX.ClearAll();
            if (GroundPaint.Instance != null && !GroundPaint.Instance.KeepBetweenRounds) GroundPaint.Instance.Clear();

            foreach (var f in fighters)
            {
                if (f == null) continue;
                Transform[] spawns = f.Team == Team.Blue ? blueSpawns : whiteSpawns;
                GetSpawn(spawns, spawnSlot[f], out Vector3 pos, out Quaternion rot);

                if (f.Health != null) f.Health.ResetState();
                if (f.Motor != null) f.Motor.Teleport(pos, rot.eulerAngles.y);
                if (f.Thrower != null) f.Thrower.Refill();
            }

            if (cam != null && LocalPlayer != null) cam.SetTarget(LocalPlayer.transform, true);
        }

        void SetControls(bool enabled)
        {
            foreach (var f in fighters)
            {
                if (f == null) continue;
                var pc = f.GetComponent<PlayerController>();
                if (pc != null) pc.InputEnabled = enabled;
                var bot = f.GetComponent<BotBrain>();
                if (bot != null) bot.Active = enabled;
            }
        }

        void SetState(MatchState state)
        {
            State = state;
            if (state == MatchState.MatchOver) PlayerController.SetCursorLocked(false);
            StateChanged?.Invoke(state);
        }

        public int AliveCount(Team team)
        {
            int n = 0;
            foreach (var f in fighters)
                if (f != null && f.Team == team && f.IsAlive) n++;
            return n;
        }

        public float AverageRedness(Team team)
        {
            float sum = 0f;
            int n = 0;
            foreach (var f in fighters)
            {
                if (f == null || f.Team != team || !f.IsAlive) continue;
                sum += f.Health.Redness;
                n++;
            }
            return n == 0 ? 1f : sum / n;
        }

        void OnFighterEliminated(RednessHealth health, TeamMember attacker)
        {
            var victim = health.GetComponent<TeamMember>();
            MatchStats.RegisterElimination(attacker);
            Elimination?.Invoke(victim, attacker);
            Spectate(victim);
        }

        void Spectate(TeamMember victim)
        {
            if (cam != null && cam.Target == victim.transform)
            {
                var next = FindSpectateTarget(victim.Team);
                if (next != null) cam.SetTarget(next.transform, false);
            }
        }

        TeamMember FindSpectateTarget(Team preferredTeam)
        {
            foreach (var f in fighters)
                if (f != null && f.Team == preferredTeam && f.IsAlive) return f;
            foreach (var f in fighters)
                if (f != null && f.IsAlive) return f;
            return null;
        }

        /// <summary>Somewhere toward the middle of the map on this team's side, for bots with nothing to do.</summary>
        public Vector3 GetRoamPoint(Team team)
        {
            float sign = team == Team.Blue ? -1f : 1f;
            return new Vector3(UnityEngine.Random.Range(-6f, 6f), 0f, sign * UnityEngine.Random.Range(-4f, 10f));
        }

        public void Rematch()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void QuitToMenu()
        {
            SceneManager.LoadScene(menuSceneName);
        }
    }
}
