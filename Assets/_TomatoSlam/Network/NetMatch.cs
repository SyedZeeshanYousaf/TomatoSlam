#if TOMATOSLAM_FUSION
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace TomatoSlam.Net
{
    /// <summary>
    /// One per online match, spawned by the host. Replicates the match rules state (round, timer, score),
    /// the tomato flood and the throw stats to clients; gives joining players a fighter (bots fill the rest);
    /// and sends one-off events (tomato throws, hits, eliminations) as RPCs.
    /// </summary>
    public class NetMatch : NetworkBehaviour
    {
        public static NetMatch Instance { get; private set; }

        [Networked] public NetworkString<_16> Room { get; set; }
        [Networked] public int State { get; set; }
        [Networked] public float TimeLeft { get; set; }
        [Networked] public float Countdown { get; set; }
        [Networked] public int Round { get; set; }
        [Networked] public int BlueWins { get; set; }
        [Networked] public int YellowWins { get; set; }
        [Networked] public int LastWinner { get; set; }
        [Networked] public int MatchWinner { get; set; }
        [Networked] public int DifficultyId { get; set; }
        [Networked] public float FloodDepth { get; set; }
        [Networked] public float StreetRedness { get; set; }
        [Networked] public NetworkBool Flooding { get; set; }
        [Networked] public int AllThrown { get; set; }
        [Networked] public int AllHits { get; set; }
        [Networked] public int AllMisses { get; set; }
        [Networked] public int AllOnGround { get; set; }

        readonly Dictionary<PlayerRef, NetFighter> humans = new Dictionary<PlayerRef, NetFighter>();
        readonly HashSet<PlayerRef> active = new HashSet<PlayerRef>();
        readonly List<PlayerRef> leaving = new List<PlayerRef>();
        NetworkObject fighterPrefab;
        bool subscribed;

        public override void Spawned()
        {
            Instance = this;

            if (HasStateAuthority)
            {
                Room = NetBridge.RoomCode;
                LastWinner = -1;
                MatchWinner = -1;
                DifficultyId = (int)GameSettings.Difficulty;

                NetBridge.TomatoLaunched += OnTomatoLaunched;
                NetBridge.BodyHit += OnBodyHit;
                NetBridge.Eliminated += OnEliminated;
                NetBridge.Teleported += OnTeleported;
                subscribed = true;

                fighterPrefab = Resources.Load<NetworkObject>("NetFighter");
                if (fighterPrefab == null)
                    Debug.LogError("[Tomato Slam] NetFighter prefab missing. Run Tomato Slam > Build Everything (with Fusion imported).");

                var mm = MatchManager.Instance;
                if (mm != null) mm.BeginNetworkMatch(SpawnFighter);
            }
            else if (TomatoFlood.Instance != null)
            {
                TomatoFlood.Instance.RemoteControlled = true;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (subscribed)
            {
                NetBridge.TomatoLaunched -= OnTomatoLaunched;
                NetBridge.BodyHit -= OnBodyHit;
                NetBridge.Eliminated -= OnEliminated;
                NetBridge.Teleported -= OnTeleported;
                subscribed = false;
            }
            if (Instance == this) Instance = null;
        }

        TeamMember SpawnFighter(Team team, int slot, Vector3 position, Quaternion rotation)
        {
            if (fighterPrefab == null) return null;
            var obj = Runner.Spawn(fighterPrefab, position, rotation, null, (runner, o) =>
            {
                var nf = o.GetComponent<NetFighter>();
                if (nf != null)
                {
                    nf.TeamId = (int)team;
                    nf.Slot = slot;
                }
            });
            return obj != null ? obj.GetComponent<TeamMember>() : null;
        }

        // ------------------------------------------------------------------ host: replicate state

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority) return;

            var mm = MatchManager.Instance;
            if (mm != null)
            {
                State = (int)mm.State;
                TimeLeft = mm.TimeLeft;
                Countdown = mm.CountdownLeft;
                Round = mm.Round;
                BlueWins = mm.Wins(Team.Blue);
                YellowWins = mm.Wins(Team.Yellow);
                LastWinner = mm.LastRoundWinner.HasValue ? (int)mm.LastRoundWinner.Value : -1;
                MatchWinner = mm.MatchWinner.HasValue ? (int)mm.MatchWinner.Value : -1;
            }

            var flood = TomatoFlood.Instance;
            if (flood != null)
            {
                FloodDepth = flood.Depth;
                StreetRedness = flood.StreetRedness;
                Flooding = flood.Flooding;
                DifficultyId = (int)flood.ActiveDifficulty;
            }

            var all = MatchStats.All;
            AllThrown = all.Thrown;
            AllHits = all.Hits;
            AllMisses = all.Misses;
            AllOnGround = all.OnGround;

            SyncPlayers();
        }

        void SyncPlayers()
        {
            active.Clear();
            foreach (var p in Runner.ActivePlayers)
            {
                active.Add(p);
                if (!humans.ContainsKey(p)) AssignSlot(p);
            }

            leaving.Clear();
            foreach (var pair in humans)
                if (!active.Contains(pair.Key)) leaving.Add(pair.Key);
            foreach (var p in leaving) ReleaseSlot(p);
        }

        /// <summary>A player joined: take over a bot on the team with fewer humans.</summary>
        void AssignSlot(PlayerRef player)
        {
            int blueHumans = 0, yellowHumans = 0;
            foreach (var f in NetFighter.All)
            {
                if (f == null || !f.Human) continue;
                if (f.TeamId == (int)Team.Blue) blueHumans++; else yellowHumans++;
            }
            int preferred = blueHumans <= yellowHumans ? (int)Team.Blue : (int)Team.Yellow;

            NetFighter pick = PickBot(preferred) ?? PickBot(1 - preferred);
            if (pick == null)
            {
                if (NetFighter.All.Count > 0) Debug.LogWarning($"[Tomato Slam] No free slot for player {player.PlayerId}.");
                return; // fighters not spawned yet: try again next tick
            }

            pick.Object.AssignInputAuthority(player);
            pick.Human = true;
            string name = player == Runner.LocalPlayer ? "Host" : $"Player {player.PlayerId}";
            pick.PlayerName = name;
            if (pick.Member != null) pick.Member.Setup(pick.Member.Team, name, true);
            humans[player] = pick;
        }

        static NetFighter PickBot(int team)
        {
            NetFighter best = null;
            foreach (var f in NetFighter.All)
            {
                if (f == null || f.Human || f.TeamId != team) continue;
                if (best == null || f.Slot < best.Slot) best = f;
            }
            return best;
        }

        /// <summary>A player left: their fighter becomes a bot again.</summary>
        void ReleaseSlot(PlayerRef player)
        {
            if (humans.TryGetValue(player, out var f) && f != null && f.Object != null)
            {
                f.Object.AssignInputAuthority(PlayerRef.None);
                f.Human = false;
                string name = $"Bot {f.Slot + 1}";
                f.PlayerName = name;
                if (f.Member != null)
                {
                    f.Member.Setup(f.Member.Team, name, false);
                    f.Member.SetLook(PlayerProfile.RandomLook());
                }
            }
            humans.Remove(player);
        }

        // ------------------------------------------------------------------ clients: mirror state

        public override void Render()
        {
            if (HasStateAuthority) return;

            NetBridge.RoomCode = Room.ToString();

            var mm = MatchManager.Instance;
            if (mm != null)
                mm.ApplyRemoteState((MatchState)State, TimeLeft, Countdown, Round, BlueWins, YellowWins, LastWinner, MatchWinner);

            var flood = TomatoFlood.Instance;
            if (flood != null) flood.ApplyRemote(FloodDepth, StreetRedness, Flooding, (Difficulty)DifficultyId);

            MatchStats.SetRemoteAll(AllThrown, AllHits, AllMisses, AllOnGround);
        }

        // ------------------------------------------------------------------ host events -> RPCs

        void OnTomatoLaunched(TomatoThrower thrower, Vector3 origin, Vector3 velocity)
        {
            var obj = thrower != null ? thrower.GetComponent<NetworkObject>() : null;
            if (obj != null) RPC_Tomato(obj.Id, origin, velocity);
        }

        void OnBodyHit(RednessHealth victim, Vector3 worldPoint, TeamMember attacker)
        {
            var obj = victim != null ? victim.GetComponent<NetworkObject>() : null;
            if (obj == null) return;
            Vector3 local = victim.transform.InverseTransformPoint(worldPoint);
            RPC_Hit(obj.Id, local, IdOf(attacker));
        }

        void OnEliminated(TeamMember victim, TeamMember attacker)
        {
            var obj = victim != null ? victim.GetComponent<NetworkObject>() : null;
            if (obj != null) RPC_Out(obj.Id, IdOf(attacker));
        }

        static void OnTeleported(CharacterMotor motor, Vector3 position, float yaw)
        {
            var nt = motor != null ? motor.GetComponent<NetworkTransform>() : null;
            if (nt != null) nt.Teleport(position, Quaternion.Euler(0f, yaw, 0f));
        }

        static NetworkId IdOf(TeamMember member)
        {
            var obj = member != null ? member.GetComponent<NetworkObject>() : null;
            return obj != null ? obj.Id : default;
        }

        T Find<T>(NetworkId id) where T : Component
        {
            if (!id.IsValid) return null;
            return Runner.TryFindObject(id, out NetworkObject obj) ? obj.GetComponent<T>() : null;
        }

        /// <summary>Clients: a look-alike tomato flies the same path (splats + sound, no damage).</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
        public void RPC_Tomato(NetworkId thrower, Vector3 origin, Vector3 velocity)
        {
            var t = Find<TomatoThrower>(thrower);
            if (t == null || t.TomatoPrefab == null) return;
            var tomato = Tomato.Spawn(t.TomatoPrefab, origin, UnityEngine.Random.rotation);
            tomato.Launch(velocity, t.Member, 0f, t.OwnColliders, true);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
        public void RPC_Hit(NetworkId victim, Vector3 localPoint, NetworkId attacker)
        {
            var health = Find<RednessHealth>(victim);
            if (health != null) health.AddRemoteSplat(localPoint, Find<TeamMember>(attacker));
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.Proxies)]
        public void RPC_Out(NetworkId victim, NetworkId attacker)
        {
            var mm = MatchManager.Instance;
            if (mm != null) mm.RaiseRemoteElimination(Find<TeamMember>(victim), Find<TeamMember>(attacker));
        }
    }
}
#endif
