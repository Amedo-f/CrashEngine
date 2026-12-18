using System.Numerics;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-28
public sealed partial class AgentLabAgent
{
    private const float CrateGravity = 50f;

    private int _crateMode;
    private int _crateRequest = 3;
    private float _crateVy;
    private bool _crateFalling;
    private bool _crateOnGround;
    private readonly List<AgentLabAgent> _crateHits = new();
    private int _crateWumpa; // Amedo

    internal bool HasCrateNode => (ComponentMask & (1u << 13)) != 0; // Amedo
    internal bool HasPickupNode => (ComponentMask & (1u << 14)) != 0; // Amedo

    // Amedo
    private void SetCrate_122EE8(uint arg1)
    {
        if ((int)arg1 < 0 || !HasCrateNode) return;
        _crateWumpa = (int)(arg1 & 0xFF);
        Trace($"crate wumpa {_crateWumpa} (SetCrate)");
    }

    // Amedo
    internal void TakeCrateWumpa_122550(int n)
    {
        if (HasPickupNode || !HasCrateNode) return;
        _crateWumpa = (uint)_crateWumpa < (uint)n ? 0 : (_crateWumpa - n) & 0xFF;
        Trace($"crate wumpa {_crateWumpa} (-{n})");
    }

    // 2026-12-03
    private void CrateApplyState_140520()
    {
        _crateVy = 0f;
        _crateMode = 0xF;
        _crateRequest = 0;
        _brokenByBody = false; // 2026-12-04
    }

    // 2026-12-05
    private void CratePartReset_140898()
    {
        _crateFalling = false;
        _crateOnGround = false;
        _crateWumpa = 0;
    }

    private void CrateStep(float dt)
    {
        if (_crateRequest != 3)
        {
            _crateMode = _crateRequest;
            _crateRequest = 3;
        }
        int result = -1;
        switch (_crateMode)
        {
            case 0:
                CrateSettle();
                result = 1;
                break;
            case 2:
                bool falling = CrateFall(dt);
                if (!falling)
                {
                    Trace($"crate landed at {GamePosition} -> slot 12");
                    TriggerEventSlot(12, null);
                    result = 1;
                }
                AgentFlags = falling ? AgentFlags | 0x1000 : AgentFlags & ~0x1000u;
                break;
        }
        if (result != -1) _crateRequest = result & 0xF;
    }

    private void CrateSettle()
    {
        var from = SyncedPlacePosition(); // 2026-12-18
        from.Y = CrashEngine.Core.GameMath.Ps2Add(from.Y, 0.9f); // 2026-12-18
        var move = new Vector3(0f, -1f, 0f);
        bool hit = RayMove(from, ref move, 0x20, _crateHits); // 2026-12-07
        _crateOnGround = hit && _crateHits.Count == 0;
        if (hit) AgentFlags &= ~0x1000u; // Amedo
    }

    // Amedo
    private void CrateLaunch_140790(Vector3 v)
    {
        _crateVy = v.Y;
        _crateRequest = 2;
        Trace($"crate launched vy {v.Y} (0x140790)");
    }

    internal void StartCrateFall()
    {
        if (_crateOnGround || _crateFalling) return;
        _crateVy = 0f;
        _crateRequest = 2;
        Trace("crate starts falling (0x140668 -> slot 11)");
        TriggerEventSlot(11, null);
    }

    private bool CrateFall(float dt)
    {
        var pos = SyncedPlacePosition(); // 2026-12-18
        var move = new Vector3(0f, CrashEngine.Core.GameMath.Ps2Mul(_crateVy, dt), 0f); // 2026-12-18
        bool hit = false;
        if (0f <= _crateVy) _crateFalling = true;
        else
        {
            hit = RayMove(pos, ref move, 1, _crateHits); // 2026-12-07
            if (_crateHits.Count > 0)
            {
                var below = _crateHits[0];
                if ((below.Instance.Source.StateFlags & 0x400) != 0)
                {
                    Trace($"crate lands on {below.Entity.Name} -> its slot 5");
                    below.TriggerEventSlot(5, this);
                    hit = true;
                }
                else
                {
                    move = new Vector3(0f, CrashEngine.Core.GameMath.Ps2Mul(_crateVy, dt), 0f); // 2026-12-18
                    Trace($"crate crushes {below.Entity.Name} -> its slot 7");
                    below.TriggerEventSlot(7, this);
                    hit = false;
                }
            }
            else if (hit) _crateOnGround = true;
            _crateFalling = !hit;
        }
        _crateVy = CrashEngine.Core.GameMath.Ps2Sub(_crateVy, CrashEngine.Core.GameMath.Ps2Mul(dt, CrateGravity)); // 2026-12-18
        var next = CrashEngine.Core.GameMath.Ps2Add(pos, move); // 2026-12-18
        if (next != pos) SetLocalPosition(next);
        return !hit;
    }

    // 2026-12-07
    private bool RayMove(Vector3 pos, ref Vector3 move, int most, List<AgentLabAgent> hits)
    {
        var query = World.StartQuery(most, 1, 0x10, true, this);
        bool hit = LineOfSight_141320(pos, ref move, 0x40, query, 0x2000);
        hits.Clear();
        for (int k = 0; k < query.Count_4; k++)
            if (query.Results_0[k] is AgentCell { Agent: var a } && !a.Destroyed && a.Entity.Active) hits.Add(a); // Amedo 2026-12-07
        return hit;
    }
}
