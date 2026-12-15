using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.Character;

// Amedo 2026-09-28
public sealed partial class CharacterController
{
    public const int DeathSlot = 0x43;
    public const ulong DeadFlag = 0x4000;
    private const uint Knocked = 1u << 15;

    public struct DamageRecord
    {
        public Vector4 Source;
        public uint Kind;
        public byte Amount; // 2026-12-14
    }

    public DamageRecord LastDamage = new() { Source = new Vector4(0f, 0f, 0f, 1f) }; // 2026-12-07
    public int Timer74;
    public int Duration78;
    public Action<int, object?>? TriggerFrom;
    public Action<bool>? SetVisible;
    public Action<string>? Log;
    private bool? _visible;

    public bool Invincible => (MotionWord & 0x400) != 0;
    public bool Dead => (State70 & DeadFlag) != 0;

    public void Damage(Vector4 point, uint kind, int amount, object? sender)
    {
        var source = new Vector3(point.X, point.Y, point.Z); // Amedo 2026-12-14
        if (CutsceneMode) return; // Amedo 2026-09-28
        var primary = this; // Amedo 2026-09-29
        CharacterController? second = null;
        if (Vehicle is { } vehicle)
        {
            if (vehicle.Driver) second = vehicle.Other;
            else if (vehicle.Other is { } driver) { primary = driver; second = this; }
        }
        int hp = primary.HitPoints;
        if (hp == 0) return;
        if (primary.Invincible && (uint)amount < 50) return;
        int now = hp > amount ? hp - amount : 0;
        var record = new DamageRecord { Source = point, Kind = kind, Amount = (byte)amount }; // 2026-12-14
        primary.LastDamage = record;
        primary.HitPoints = now;
        if (second is not null)
        {
            second.LastDamage = record;
            second.HitPoints = now;
        }
        if (amount != 0) Log?.Invoke($"[player] damage {amount} (kind 0x{kind:X}) hp {hp} -> {now}{(now == 0 ? " DEAD" : "")}{(second is not null ? " (vehicle pair)" : "")} from {(sender as CrashEngine.Core.Component)?.Entity?.Name ?? "-"}"); // Amedo 2026-09-30
        if (now == 0)
        {
            primary.Die(sender);
            second?.Die(sender);
            return;
        }
        if (now == hp) return;
        primary.HurtAndGuard(sender, source); // 2026-12-14
        second?.HurtAndGuard(sender, source); // 2026-12-14
    }

    // Amedo 2026-09-29
    private void Die(object? sender)
    {
        InputDisabled = 0xFFFFFFFF;
        State70 |= DeadFlag;
        if (TriggerFrom is not null) TriggerFrom(DeathSlot, sender);
        else _trigger(DeathSlot);
    }

    private void HurtAndGuard(object? sender, Vector3 source)
    {
        Hurt(sender, source); // 2026-12-14
        if (Invincible) return;
        MotionWord |= 0x400;
        Duration78 = (int)(9000f + 9000f);
        State70 = (State70 & ~0xF0ul) | 0x10;
    }

    public void SetInvincible(int mode)
    {
        if (Invincible) return;
        MotionWord |= 0x400;
        State70 = (State70 & ~0xF0ul) | 0x10;
        Duration78 = mode == 0 ? (int)(9000f * 2f) : (int)Math.Min(9000.0 * GoldenSeconds, int.MaxValue); // Amedo 2026-10-04
    }

    // 2026-12-14
    private void Hurt(object? sender, Vector3 source)
    {
        var m = PlaceMatrix();
        float gravity = Param(1);
        var hit = SenderPosition(sender, source);
        var back = GameMath.Ps2Mul(Velocity, 0.25f);
        float x = GameMath.Ps2Sub(GameMath.Ps2Sub(m.M41, back.X), hit.X);
        float z = GameMath.Ps2Sub(GameMath.Ps2Sub(m.M43, back.Z), hit.Z);
        int angle = 0;
        float lengthSquared = GameMath.Ps2Add(GameMath.Ps2Mul(x, x), GameMath.Ps2Mul(z, z));
        if (!(lengthSquared < 1e-6f))
        {
            float scale = GameMath.Ps2Div(5f, GameMath.Ps2Sqrt(lengthSquared));
            z = GameMath.Ps2Mul(z, scale);
            x = GameMath.Ps2Mul(x, scale);
            angle = GameMath.SignedAngleAboutY_18DDD0(new Vector4(m.M31, m.M32, m.M33, m.M34), new Vector4(x, 0f, z, m.M44));
        }
        int slot = angle < -0x6000 || 0x6000 < angle ? 0x51 : angle < -0x2000 ? 0x52 : 0x2000 < angle ? 0x53 : 0x50;
        MotionFlagsHigh |= Knocked;
        Log?.Invoke($"[player] hurt: knockback ({x:0.##}, 12.5, {z:0.##}) angle 0x{angle & 0xFFFF:X4} slot 0x{slot:X}");
        Launch(new Vector3(x, 12.5f, z), false, gravity, slot);
    }

    public Func<object, PlaceTransform?>? PlaceOfOwner; // Amedo 2026-12-14

    // Amedo 2026-12-14
    private Vector3 SenderPosition(object? sender, Vector3 source)
    {
        if (sender is null) return source;
        if (sender is CharacterController c) return c.SyncedPosition();
        if (ReferenceEquals(sender, Self)) return SyncedPosition();
        if (PlaceOfOwner?.Invoke(sender) is not { } place) return source;
        place.SyncPosition();
        return new Vector3(place.Position.X, place.Position.Y, place.Position.Z);
    }

    private void InvincibilityTimer()
    {
        if ((State70 & 0xF0) != 0x30)
        {
            Timer74 = Ticks;
            State70 = (State70 & ~0xFul) | ((State70 >> 4) & 0xF);
            State70 = (State70 & ~0xF0ul) | 0x30;
        }
        if ((State70 & 0xF) != 1)
        {
            if (GoldenCheck_2C8260?.Invoke(this) == true) InvincibilityEnd_131760(); // Amedo
            return;
        }
        int elapsed = Ticks - Timer74;
        if ((MotionFlagsHigh & Knocked) != 0 && GameMath.Trunc(GameMath.Ps2Mul(AnimationPlayback.ClockUnitsPerSecond, 0.3f)) <= elapsed) MotionFlagsHigh &= ~Knocked; // 2026-12-14
        if (Duration78 <= elapsed)
        {
            InvincibilityEnd_131760(); // Amedo
            return;
        }
        if (HitPoints < 3)
        {
            int period = GameMath.Trunc(GameMath.Ps2Mul(AnimationPlayback.ClockUnitsPerSecond, 0.2f)); // 2026-12-14
            int e = elapsed;
            while (period <= e) e -= period;
            Visible(GameMath.Ps2Mul(GameMath.Ps2Mul(GameMath.CvtSW(e), AnimationPlayback.SecondsPerClockUnit), 5f) <= 0.8f); // 2026-12-14
        }
        else Visible(true);
    }

    // Amedo
    private void InvincibilityEnd_131760()
    {
        InvincibilityEnded?.Invoke(); // Amedo 2026-10-04
        Visible(true);
        MotionWord &= ~0x400;
        State70 &= ~0xF0ul;
    }

    public Func<int, int>? InstanceInt_2619D8; // Amedo
    public Action? ClearTriggers_110; // Amedo
    public Action? IdleSlot_211D30; // Amedo

    // Amedo
    public void Reset_131888()
    {
        BaseVertical = 0f;
        State70 &= ~0xFFul;
        State70 &= ~0x3000ul;
        GroundPoint = SyncedPosition(); // 2026-12-14
        ClearTriggers_110?.Invoke();
        if (HasJump) Jump.Reset_149810(); // 2026-12-14
        if (HasCrouch) Crouch.Reset_15EB20(); // 2026-12-14
        if (HasSpin) Spin.Reset_15FF48(); // 2026-12-14
        ClearSharedTail();
        Pushed = null;
        if (InstanceInt_2619D8?.Invoke(0) != 4 && StandHull is not null) LiftOntoGround_136890(2f, 20f);
        if (Vehicle is null) IdleSlot_211D30?.Invoke();
    }

    // Amedo
    public void ApplyState_131B58()
    {
        uint sf = Self is { } self ? StateFlagsOf?.Invoke(self) ?? 0u : 0u;
        MotionPartReset_140230();
        MotionWord = (MotionWord & ~0x100) | ((sf & 0x200) != 0 ? 0x100 : 0);
        MotionWord = (MotionWord & ~0x200) | ((sf & 0x8000) != 0 ? 0x200 : 0);
        MotionWord = (MotionWord & ~0x400) | ((sf & 0x10000) != 0 ? 0x400 : 0);
        MotionWord = (MotionWord & ~0x1000) | ((sf & 0x20000) != 0 ? 0x1000 : 0);
        MotionFlags = (MotionFlags & ~1) | ((sf & 0x40000) != 0 ? 1 : 0);
        HitPoints = InstanceInt_2619D8?.Invoke(2) ?? HitPoints;
        if ((MotionFlags & 1) != 0) SnapToGround_13D428();
        State70 = ((State70 & ~0xFul) | 2) & ~0xF1ul;
        BaseVertical = 0f;
        State70 &= ~0x3000ul;
        HomeChunk_90 = null;
        GroundPoint = SyncedPosition(); // 2026-12-14
        Remake_13F890(); // 2026-12-14
        ClearTriggers_110?.Invoke();
        ClearSharedTail();
        ReleaseInstanceHull_1EFF28?.Invoke(); // 2026-12-14
        AltShape_1F0168(null);
        if (Self is { } owner) SetInstanceFlags?.Invoke(owner, 0x20000);
        Pushed = null;
    }

    // 2026-12-14
    private void Remake_13F890()
    {
        DestroyComponents_1351A0(true); // 2026-12-10
        CreateComponents_134F18(true); // 2026-12-04
    }

    public Action? ReleaseParts_23CF38; // 2026-12-14
    public Action? StopRunners_23E498; // 2026-12-14
    public Action? MarkMoved_197048; // 2026-12-14

    // 2026-12-14
    internal void ConstructContact_11C278()
    {
        LastDamage.Kind = 0;
        LastDamage.Amount = 0;
        LastDamage.Source = new Vector4(0f, 0f, 0f, 1f);
    }

    // 2026-12-14
    public void Freeze_13C118()
    {
        ResetFall_13F820();
        Release_132FB0();
        ConstructContact_11C278();
        if (Self is { } owner) ClearInstanceFlags?.Invoke(owner, 0x10);
        MotionWord |= 0x100000;
        ReleaseParts_23CF38?.Invoke();
        StopRunners_23E498?.Invoke();
    }

    // 2026-12-14
    public void Unfreeze_13C238()
    {
        var place = PlaceOf!();
        place.RotateAndTranslate_18AFA8();
        var facing = new Vector4(place.Matrix.M31, 0f, place.Matrix.M33, place.Matrix.M34);
        if (GameMath.Ps2Add(GameMath.Ps2Mul(facing.X, facing.X), GameMath.Ps2Mul(facing.Z, facing.Z)) < 1e-6f)
        {
            place.RotateAndTranslate_18AFA8();
            facing = new Vector4(place.Matrix.M21, 0f, place.Matrix.M23, place.Matrix.M24);
        }
        float k = GameMath.InvLength_11C030(2.4999998e-09f, facing);
        var turn = GameMath.Along_185A40(new Vector3(GameMath.Ps2Mul(facing.X, k), GameMath.Ps2Mul(facing.Y, k), GameMath.Ps2Mul(facing.Z, k)));
        place.SyncRotation();
        if (place.TurnTo(PlaceTransform.AsVector(GameMath.MatrixToQuat_186900(turn)))) MarkMoved_197048?.Invoke();
        MotionWord &= ~0x100000;
        if (Self is { } owner) SetInstanceFlags?.Invoke(owner, 0x10);
    }

    // Amedo
    internal void MotionPartReset_140230()
    {
        MotionWord = 3 | 0x1E000 | 0x20000 | 0x40000 | 0x80000;
        Gravity = 0f; // 2026-12-05
        MotionFlags = GravityOn;
        MotionFlagsHigh = 0;
        TurnRate = 0;
        Limbs.Accumulated = Vector3.Zero;
        Limbs.Smoothed = Vector3.Zero;
        Efficiency = 0f; // 2026-12-05
        Forward = Side = Vertical = AccelScale = 0f;
    }

    // Amedo
    private void ClearSharedTail()
    {
        MoveTurn = MoveZ = MoveX = 0f;
        Cross = Square = Circle = RightMinusLeft = 0f;
        InputDisabled = 0;
        Move = Vector3.Zero;
        SpinKickCooldown = 0f;
        SlideKickCooldown = 0f;
        SetSurface_13F658(_world.SurfaceAt(0));
        State70 &= ~0xF00ul;
        StandingOn = null;
        SupportModel = null;
        StandingPart = -1;
        GroundNormal = Vector3.UnitY;
        Velocity = Vector3.Zero;
        Mode270 = 0;
        CenterOffset = 0f;
        Offset27C = 0f;
        PrevCenter_280 = GroundPoint;
        Override1A0 = Vector3.Zero;
        CrushCounter_CC = 0;
    }

    private void Visible(bool on)
    {
        if (_visible == on) return;
        _visible = on;
        SetVisible?.Invoke(on);
    }
}
