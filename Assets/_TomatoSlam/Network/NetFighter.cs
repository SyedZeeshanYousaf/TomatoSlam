#if TOMATOSLAM_FUSION
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace TomatoSlam.Net
{
    /// <summary>
    /// Networked fighter. The host runs the real fighter (motor, thrower, bot AI, health);
    /// clients show a puppet that follows the host (NetworkTransform) and mirrors redness, throws and ammo.
    /// Humans send their controls to the host with an RPC 30 times a second.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class NetFighter : NetworkBehaviour
    {
        public static readonly List<NetFighter> All = new List<NetFighter>();

        [Networked] public int TeamId { get; set; }
        [Networked] public int Slot { get; set; }
        [Networked] public NetworkBool Human { get; set; }
        [Networked] public NetworkString<_16> PlayerName { get; set; }
        /// <summary>Packed avatar look + 1 (0 = not set yet).</summary>
        [Networked] public int LookCode { get; set; }

        [Networked] public float Redness { get; set; }
        [Networked] public NetworkBool Out { get; set; }
        [Networked] public NetworkBool Grounded { get; set; }
        [Networked] public NetworkBool Charging { get; set; }
        [Networked] public float Charge { get; set; }
        [Networked] public int ThrowSeq { get; set; }
        [Networked] public NetworkBool ThrowFromCharge { get; set; }
        [Networked] public int Ammo { get; set; }
        [Networked] public NetworkBool NearCrate { get; set; }
        [Networked] public int StatThrown { get; set; }
        [Networked] public int StatHits { get; set; }
        [Networked] public int StatMisses { get; set; }
        [Networked] public int StatOnGround { get; set; }
        [Networked] public int StatOuts { get; set; }

        const float SendInterval = 1f / 30f;
        const float InputTimeout = 0.5f;

        public TeamMember Member { get; private set; }
        CharacterMotor motor;
        TomatoThrower thrower;
        RednessHealth health;
        BotBrain bot;
        PlayerController pc;
        IThrowAnimator anim;

        readonly PlayerInputApplier applier = new PlayerInputApplier();
        PlayerInputState remoteInput;
        float lastInputTime = -10f;
        float sendTimer;

        bool wasLocal;
        int seenThrowSeq;
        bool seenCharging;
        int seenTeam = -1;
        bool seenHuman;
        string seenName = "";
        int seenLook;
        string sentName = "";

        public override void Spawned()
        {
            All.Add(this);
            Member = GetComponent<TeamMember>();
            motor = GetComponent<CharacterMotor>();
            thrower = GetComponent<TomatoThrower>();
            health = GetComponent<RednessHealth>();
            bot = GetComponent<BotBrain>();
            pc = GetComponent<PlayerController>();
            anim = GetComponent<BlockyAnimator>();

            if (pc != null) pc.enabled = false;

            if (HasStateAuthority)
            {
                thrower.ThrowStarted += OnThrowStarted;
            }
            else
            {
                // Puppet: the host moves and decides everything.
                motor.Puppet = true;
                if (bot != null) bot.enabled = false;
                seenThrowSeq = ThrowSeq;
                if (MatchManager.Instance != null) MatchManager.Instance.RegisterRemoteFighter(Member);
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            All.Remove(this);
            if (thrower != null) thrower.ThrowStarted -= OnThrowStarted;
            if (!HasStateAuthority && MatchManager.Instance != null) MatchManager.Instance.UnregisterFighter(Member);
        }

        void OnThrowStarted(bool fromCharge)
        {
            ThrowSeq++;
            ThrowFromCharge = fromCharge;
        }

        // ------------------------------------------------------------------ controls

        void Update()
        {
            if (Object == null || !Object.IsValid) return;

            if (HasStateAuthority)
            {
                if (bot != null && bot.enabled == Human) bot.enabled = !Human;
                if (!Human) return;

                PlayerInputState s;
                if (HasInputAuthority)
                {
                    s = LocalInput.State; // the host's own fighter
                }
                else
                {
                    s = remoteInput;
                    if (Time.time - lastInputTime > InputTimeout)
                    {
                        s.Move = Vector3.zero;
                        s.FireHeld = false;
                        s.Sprint = false;
                    }
                }

                var mm = MatchManager.Instance;
                bool playing = mm != null && mm.State == MatchState.Playing;
                applier.Apply(Member, motor, thrower, s, playing);
            }
            else if (HasInputAuthority)
            {
                sendTimer -= Time.deltaTime;
                if (sendTimer <= 0f)
                {
                    sendTimer = SendInterval;
                    var s = LocalInput.State;
                    int flags = (s.Sprint ? 1 : 0) | (s.FireHeld ? 2 : 0);
                    RPC_Input(s.Move, s.Yaw, s.Aim, flags, s.Jumps, s.Fires, s.Cancels);
                }
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_Input(Vector3 move, float yaw, Vector3 aim, int flags, int jumps, int fires, int cancels)
        {
            remoteInput = new PlayerInputState
            {
                Move = move,
                Yaw = yaw,
                Aim = aim,
                Sprint = (flags & 1) != 0,
                FireHeld = (flags & 2) != 0,
                Jumps = jumps,
                Fires = fires,
                Cancels = cancels
            };
            lastInputTime = Time.time;
        }

        /// <summary>A player sends their own name and avatar to the host when they take a fighter.</summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_Profile(string playerName, int look)
        {
            if (!Human || Member == null) return;
            string clean = PlayerProfile.Clean(playerName);
            if (string.IsNullOrEmpty(clean)) clean = "Player";
            Member.Setup(Member.Team, clean, true);
            Member.SetLook(look & 0xFFFF);
        }

        // ------------------------------------------------------------------ host -> networked state

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || Member == null) return;

            TeamId = (int)Member.Team;
            if (sentName != Member.DisplayName)
            {
                sentName = Member.DisplayName;
                PlayerName = sentName;
            }
            LookCode = Member.Look + 1;

            Redness = health.Redness;
            Out = health.IsOut;
            Grounded = motor.IsGrounded;
            Charging = thrower.IsCharging;
            Charge = thrower.Charge;
            Ammo = thrower.Ammo;
            NearCrate = thrower.NearCrate;

            var r = MatchStats.For(Member);
            StatThrown = r.Thrown;
            StatHits = r.Hits;
            StatMisses = r.Misses;
            StatOnGround = r.OnGround;
            StatOuts = r.Outs;
        }

        // ------------------------------------------------------------------ every machine: visuals

        public override void Render()
        {
            var mm = MatchManager.Instance;

            // Which fighter is mine? (input authority can arrive after spawn, or change when someone leaves)
            bool local = HasInputAuthority;
            if (local != wasLocal)
            {
                wasLocal = local;
                if (pc != null) pc.enabled = local;
                // Tell the host my name and avatar (it updates everyone).
                if (local) RPC_Profile(PlayerProfile.Name, PlayerProfile.Look);
            }
            if (local && mm != null && mm.LocalPlayer != Member) mm.SetLocalPlayer(Member);

            if (HasStateAuthority) return;

            if (mm != null) mm.RegisterRemoteFighter(Member); // no-op when already registered

            string name = PlayerName.ToString();
            if (TeamId != seenTeam || Human != seenHuman || name != seenName)
            {
                seenTeam = TeamId;
                seenHuman = Human;
                seenName = name;
                Member.Setup((Team)TeamId, string.IsNullOrEmpty(name) ? "Player" : name, Human);
            }
            if (LookCode != seenLook)
            {
                seenLook = LookCode;
                if (LookCode > 0) Member.SetLook(LookCode - 1);
            }

            health.ApplyRemote(Redness, Out);
            motor.SetPuppetGrounded(Grounded);
            thrower.ApplyRemote(Ammo, Charging, Charge, NearCrate);

            if (ThrowSeq != seenThrowSeq)
            {
                seenThrowSeq = ThrowSeq;
                anim?.PlayThrow(ThrowFromCharge);
            }
            else if (Charging && !seenCharging)
            {
                anim?.OnChargeStarted();
            }
            else if (!Charging && seenCharging)
            {
                anim?.OnChargeCancelled();
            }
            seenCharging = Charging;

            MatchStats.SetRemoteFor(Member, StatThrown, StatHits, StatMisses, StatOnGround, StatOuts);
        }
    }
}
#endif
