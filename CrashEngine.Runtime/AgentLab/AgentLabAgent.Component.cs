using CrashEngine.Importer;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabAgent
{
    private AkuMask? _mask;

    public int? MaskState => _mask?.State;
    private bool _renderedLoose = true;
    public bool Rendered => ControllerType >= 0 ? (AgentFlags & 0x400) != 0 : _renderedLoose;

    private void AddComponent(uint arg0)
    {
        if ((arg0 & 0x100) != 0 && (_mask is not null || _bossAim is not null || _spline is not null || _skate is not null)) return; // Amedo
        int type = (int)(arg0 & 0xFF);
        switch (type) // Amedo
        {
            case 0:
                ClearComponent_23DC90();
                _bossAim = new BossAim_115D88(this);
                return;
            case 1:
                ClearComponent_23DC90();
                _mask = new AkuMask(this).Construct_116D48(1); // 2026-12-14
                _mask.Start_1219C8(); // 2026-12-14
                return;
            case 2: // Amedo
                ClearComponent_23DC90();
                _spline = new SplineFollower_121F48();
                return;
            case 3: // Amedo
                ClearComponent_23DC90();
                _skate = new SkateController_121FD0(this);
                SkateStart_1220F8(_skate);
                return;
        }
    }

    // Amedo
    private void ClearComponent_23DC90()
    {
        _mask?.Stop_121A58(); // 2026-12-18
        if (_bossAim?.Owner?.Anim is { } anim) _bossAim.Detach_121960(anim);
        _bossAim = null;
        _mask = null;
        _spline = null; // Amedo
        _skate = null; // Amedo
    }

    // 2026-12-14
    private void SetMaskControllerIds_121D78(List<uint> args)
    {
        if (_mask is not { Kind_0: 1 } mask) return;
        int count = args.Count > 6 ? (int)(args[6] & 0xF) : 0;
        for (int i = 0; i < count; i++)
        {
            uint word = i / 2 < args.Count ? args[i / 2] : 0u; // Amedo 2026-12-14
            int at = (mask.Flags_D >> 2) & 0xF;
            mask.Flags_D = (byte)((mask.Flags_D & 0xC3) | (((at + 1) & 0xF) << 2));
            mask.SetIdHalf(at, (ushort)(i % 2 == 0 ? word & 0xFFFF : word >> 16));
        }
        SetTrailSystem_23E8A8(mask.BoostTrail_20, mask.Ids_10[2]);
        SetTrailSystem_23E8A8(mask.UnusedTrail_90, mask.Ids_10[1]);
        ushort first = mask.Ids_10[0];
        for (int i = 0; i < 3; i++)
        {
            SetTrailSystem_23E8A8(mask.Trails_100[i], (ushort)(first + i));
            mask.Trails_100[i][8] = (mask.Trails_100[i][8] & 0xFF00FFFFu) | (5u << 16);
        }
    }

    // 2026-12-14
    private void ResetMaskController_121EB8()
    {
        if (_mask is not { Kind_0: 1 } mask) return;
        ClearTrails();
        ClearAgentFlags(0x8);
        SetRendered(false);
        ClearTrails();
        mask.State_C = 0;
    }

    // Amedo 2026-10-01
    private System.Numerics.Matrix4x4 _motionPrev, _motionCur;
    private float _motionDt;
    private bool _motionValid;

    // Amedo 2026-10-01
    internal bool HasMotionComponent => (Instance.Source.StateFlags & 0x20) != 0;

    // Amedo 2026-10-01
    private void UpdateMotionComponent_192270()
    {
        if (!HasMotionComponent) return;
        if (!_motionValid || !World.ChunkClocksRunning) // Amedo
        {
            ResetMotionComponent_192130();
            return;
        }
        _motionPrev = _motionCur;
        var place = Place; // 2026-12-13
        place.RotateAndTranslate_18AFA8(); // 2026-12-13
        _motionCur = place.Matrix; // 2026-12-13
        _motionDt = CrashEngine.Core.GameMath.Ps2Mul((int)Math.Round(World.Dt * 9000.0), CrashEngine.Core.AnimationPlayback.SecondsPerClockUnit); // 2026-12-13
    }

    // Amedo 2026-10-01
    private void ResetMotionComponent_192130()
    {
        _motionDt = 0.016666668f;
        var place = Place; // 2026-12-13
        place.RotateAndTranslate_18AFA8(); // 2026-12-13
        _motionPrev = place.Matrix; // 2026-12-13
        _motionCur = _motionPrev;
        _motionValid = true;
    }

    // Amedo 2026-10-05
    internal System.Numerics.Vector3? MotionVelocity_192438()
    {
        if (!HasMotionComponent) return null;
        var (prev, cur, dt) = MotionFrames_192360();
        return CrashEngine.Core.GameMath.MovementVelocity_192438(prev, cur, dt); // 2026-12-13
    }

    // Amedo 2026-10-01
    internal (System.Numerics.Matrix4x4 Prev, System.Numerics.Matrix4x4 Cur, float Dt) MotionFrames_192360()
    {
        if (!_motionValid) ResetMotionComponent_192130();
        return (_motionPrev, _motionCur, _motionDt);
    }

    // Amedo 2026-10-01
    internal void MotionGroup_192270()
    {
        if (_destroyed || !Entity.Active) return;
        UpdateMotionComponent_192270();
    }

    // Amedo 2026-10-01
    internal void ObjectComponent_114()
    {
        if (_destroyed || !Entity.Active) return;
        if (_mask is not null) _mask.Frame_117070(); // 2026-12-14
        else if (_spline is { } spline) SplineUpdate_118E48(spline); // 2026-12-18
        else if (_skate is { } skate) SkateFrame_1197D8(skate); // Amedo
    }

    // Amedo 2026-10-01
    internal void CrateGroup_17A9A0()
    {
        if (_destroyed || !Entity.Active || ControllerType != 13) return;
        CrateStep(CrashEngine.Core.GameMath.Ps2Mul(CrashEngine.Core.GameMath.CvtSW((int)Math.Round(World.Dt * 9000.0)), CrashEngine.Core.AnimationPlayback.SecondsPerClockUnit)); // 2026-12-18
    }

    // 2026-12-18
    internal void AgentNodeUpdate_17A9A0()
    {
        if (_destroyed || !InChunk_A0) return; // Amedo
        if (!Chunk.Drew_800000 && (AgentFlags & 0x200) != 0) SetDrawn_200(false);
    }

    public void SetRendered(bool on)
    {
        if (ControllerType >= 0) AgentFlags = on ? AgentFlags | 0x400 : AgentFlags & ~0x400u;
        else _renderedLoose = on;
        ApplyRendered();
    }

    private void ApplyRendered()
    {
        if (Anim is { } anim && anim.VisibleRoot is { } shown) // Amedo 2026-09-28
        {
            shown.Active = Rendered;
            return;
        }
        if (Anim is { NoModel: true }) return; // 2026-12-03
        foreach (var child in Entity.Children) child.Active = Rendered;
    }

    internal void PlaySlot(int slot, float blend, bool loop)
    {
        if (Anim is null) return;
        if (GameObject is { } own && (slot >= own.OGISlots.Count || own.OGISlots[slot] == 0xFFFF)) return; // Amedo
        var group = Anim.Groups.FirstOrDefault(g => g.SlotIndex == slot);
        if (group is null)
        {
            if (Anim.ModelGroups.FirstOrDefault(g => g.SlotIndex == slot) is { } model) // Amedo 2026-09-28
            {
                Trace($"slot {slot}: model only (OGI {model.Ogi.GetID():X})");
                Anim.ShowModel(model, blend);
                AttachCollision_1A11D0(); // 2026-12-06
            }
            else Anim.RequestNone(blend);
            if (!Rendered) ApplyRendered();
            return;
        }
        bool blends = 0f < blend && CrashEngine.Core.GameMath.Trunc(CrashEngine.Core.GameMath.Ps2Mul(blend, 9000f)) != 0; // 2026-12-14
        uint flags = (loop ? AnimatedObject.LoopFlag : 0u) | (blends ? AnimatedObject.BlendFlag : 0u) | AnimatedObject.AppendFlag;
        Anim.Request(group, flags, blend, 1f);
        AttachCollision_1A11D0(); // 2026-12-06
        if (!Rendered) ApplyRendered();
    }
}
