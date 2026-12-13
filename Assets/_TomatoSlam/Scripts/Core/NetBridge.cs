using System;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// The only link between the game and the networking layer (Photon Fusion, in Assets/_TomatoSlam/Network).
    /// The game raises these hooks; the network layer fills them in. With no network layer (or offline play)
    /// everything stays null and the game runs exactly as before.
    /// </summary>
    public static class NetBridge
    {
        /// <summary>True while connected to an online session.</summary>
        public static bool IsOnline;
        /// <summary>True offline, and on the host when online. Only the server runs the rules.</summary>
        public static bool IsServer = true;
        public static bool IsClientOnly => IsOnline && !IsServer;

        /// <summary>Room code players type to join.</summary>
        public static string RoomCode = "";
        /// <summary>Last connection message for the menu (errors, "Connecting...").</summary>
        public static string Status = "";

        // ---- set by the network layer -------------------------------------------------
        public static Action<string> Host;
        public static Action<string> Join;
        public static Action Leave;
        public static bool Available => Host != null && Join != null;

        // ---- raised by the game (host side) -------------------------------------------
        /// <summary>The Arena scene is loaded and MatchManager is waiting for the network to spawn fighters.</summary>
        public static Action ArenaReady;
        /// <summary>(thrower, origin, velocity, locked target or null) a real tomato was launched on the host.</summary>
        public static Action<TomatoThrower, Vector3, Vector3, TeamMember> TomatoLaunched;
        /// <summary>(victim, world point, attacker) a hit landed on the host.</summary>
        public static Action<RednessHealth, Vector3, TeamMember> BodyHit;
        /// <summary>(victim, attacker) someone is out, on the host.</summary>
        public static Action<TeamMember, TeamMember> Eliminated;
        /// <summary>(motor, position, yaw) a fighter was teleported on the host (no sliding on clients).</summary>
        public static Action<CharacterMotor, Vector3, float> Teleported;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            IsOnline = false;
            IsServer = true;
            RoomCode = "";
            Status = "";
            ArenaReady = null;
            TomatoLaunched = null;
            BodyHit = null;
            Eliminated = null;
            Teleported = null;
            // Host / Join / Leave are re-registered by the network layer on load.
        }

        public static string NewRoomCode()
        {
            const string letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            var c = new char[4];
            for (int i = 0; i < c.Length; i++) c[i] = letters[UnityEngine.Random.Range(0, letters.Length)];
            return new string(c);
        }
    }

    /// <summary>One frame of a human's controls, already turned into world space by the client's camera.</summary>
    public struct PlayerInputState
    {
        public Vector3 Move;   // world planar direction, length 0..1
        public float Yaw;      // facing (camera yaw)
        public Vector3 Aim;    // world point under the crosshair
        public bool Sprint;
        public bool FireHeld;
        public int Jumps;      // press counters: a change = a press (never lost between network sends)
        public int Fires;
        public int Cancels;
    }

    /// <summary>The local human's latest controls (written by PlayerController when online).</summary>
    public static class LocalInput
    {
        public static PlayerInputState State;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => State = default;
    }

    /// <summary>Applies a human's controls to a fighter on the server (same rules as offline PlayerController).</summary>
    public class PlayerInputApplier
    {
        int lastJumps, lastFires, lastCancels;
        bool initialised;

        public void Apply(TeamMember member, CharacterMotor motor, TomatoThrower thrower, in PlayerInputState s, bool enabled)
        {
            if (!initialised)
            {
                lastJumps = s.Jumps; lastFires = s.Fires; lastCancels = s.Cancels;
                initialised = true;
            }
            bool jump = s.Jumps != lastJumps, fire = s.Fires != lastFires, cancel = s.Cancels != lastCancels;
            lastJumps = s.Jumps; lastFires = s.Fires; lastCancels = s.Cancels;

            if (!enabled || member == null || !member.IsAlive)
            {
                motor.MoveInput = Vector3.zero;
                motor.Sprint = false;
                if (thrower.IsCharging) thrower.CancelCharge();
                return;
            }

            Vector3 move = s.Move;
            move.y = 0f;
            motor.MoveInput = Vector3.ClampMagnitude(move, 1f);
            motor.Sprint = s.Sprint;
            motor.TargetYaw = s.Yaw;
            if (jump) motor.Jump();

            if (fire) thrower.BeginCharge();
            if (thrower.IsCharging)
            {
                if (cancel) thrower.CancelCharge();
                else if (!s.FireHeld) thrower.ReleaseAt(s.Aim);
            }
        }
    }
}
