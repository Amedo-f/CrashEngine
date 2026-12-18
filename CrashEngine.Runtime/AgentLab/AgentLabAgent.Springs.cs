using System.Numerics;
using CrashEngine.Runtime.Physics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed partial class AgentLabAgent
{
    private bool HasExit(int exit) => exit != WholeBody && ExitNodeKnown(exit); // Amedo

    private void AttachSpring_24CE40(List<uint> a)
    {
        uint Arg(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(Arg(i));
        uint flags = Arg(9);
        int holderExit = (int)(Arg(10) & 0xFF), ownExit = (int)((Arg(10) >> 8) & 0xFF);
        var point = new Vector3(F(5), F(6), F(7));
        AgentLabAgent? holder = null;
        if ((flags & 0x200000) != 0)
        {
            if (!_hasFocusObject || _focusObject is not { } focus) return;
            if (focus.Asleep || focus.Destroyed) // 2026-12-04
            {
                _hasFocusObject = _hasFocusPosition = false;
                _focusObject = null;
                return;
            }
            if (ReferenceEquals(focus, this)) return;
            holder = focus;
        }
        Vector3 p;
        if (holder is not null) // 2026-12-13
        {
            var holderPlace = holder.Place;
            holderPlace.RotateAndTranslate_18AFA8();
            p = GameMath.Transform3(holderPlace.Matrix, point);
        }
        else p = SourcePosition(SourceNone, SourceNone, (int)(flags & 0xF), point);
        Vector4? ownOffset = (flags & 0x100000) != 0 ? new Vector4(F(1), F(2), F(3), F(4)) : null; // 2026-12-13
        Vector3 q;
        if (ownExit != WholeBody)
        {
            var m = ExitAnchor_293B70(ownExit);
            q = m.Translation; // 2026-12-13
            if (ownOffset is { } o) q = GameMath.Ps2Add(q, GameMath.Rotate3(m, new Vector3(o.X, o.Y, o.Z))); // 2026-12-13
        }
        else // 2026-12-13
        {
            q = SyncedPlacePosition();
            if (ownOffset is { } o) q = GameMath.Ps2Add(q, TurnedByPlace(o)); // 2026-12-13
        }
        float length = (flags & 0x400000) != 0 ? F(13) : GameMath.Ps2Distance(q, p); // 2026-12-13
        if (holder is not null) p = point;
        AgentLabAgent? hung = null;
        if ((flags & 0xFFFF0) != 0xFFFF0) hung = Spawn((ushort)((flags >> 4) & 0xFFFF), null, q, Matrix4x4.Identity, null);
        AttachSpring_195F20(p, ownExit, ownOffset, hung, holder, holderExit, F(11), F(12), length);
        if (hung is not null && (flags & 0x800000) != 0) hung.AgentFlags &= ~0x10u;
    }

    private bool AttachSpring_195F20(Vector3 point, int ownExit, Vector4? ownOffset, AgentLabAgent? hung, AgentLabAgent? holder, int holderExit,
                                     float stiffness, float damping, float length)
    {
        AttachmentsOf_196E20(); // Amedo
        if (Add_195E48(hung) is not { } node) return false;
        SetAttachmentExitPoint_192EA0(node, ownExit);
        SetAttachmentSpring_192D08(node, point, ownOffset, holder, holderExit, stiffness, damping);
        node.Length = length;
        if (hung is not null) HangFromHolder_192F10(node, hung);
        Trace($"spring to {holder?.Entity.Name ?? $"{point}"} (stiffness {stiffness}, damping {damping}, length {length:0.###}){(hung is not null ? $", hangs {hung.Entity.Name}" : "")}");
        return true;
    }

    // Amedo
    private void SetAttachmentSpring_192D08(Attachment node, Vector3 point, Vector4? ownOffset, AgentLabAgent? holder, int holderExit, float stiffness, float damping)
    {
        node.SpringPoint = point;
        node.Holder = holder;
        node.Stiffness = stiffness;
        node.Damping = damping;
        if (holder is not null && (holderExit & 0xFF) != WholeBody) node.HolderExit = holderExit & 0xFF; // 2026-12-18
        if (ownOffset is { } o)
        {
            var relative = Matrix4x4.Identity; // 2026-12-13
            relative.M41 = o.X; // 2026-12-13
            relative.M42 = o.Y; // 2026-12-13
            relative.M43 = o.Z; // 2026-12-13
            relative.M44 = o.W; // 2026-12-13
            node.Relative = relative; // 2026-12-13
            node.Flags |= RelativeFlag; // Amedo
        }
        node.Mode = SpringMode;
        node.Kind = KindSpring;
    }

    private void DetachAllSprings_1969B0()
    {
        if (!_pathAllocated) return; // Amedo
        for (int i = 0; i < _attachments.Count;)
        {
            var node = _attachments[i];
            if (node.Mode != SpringMode)
            {
                i++;
                continue;
            }
            if (node.Child is { } beam)
            {
                if (node.Hang)
                {
                    Trace($"spring released, {beam.Entity.Name} goes to sleep");
                    beam.ReleaseParts_23CF38(); // 2026-12-14
                    beam.Sleep_197508();
                }
                if (!UnlinkInstance_196520(beam)) i++;
                if (!_pathAllocated) break;
                continue;
            }
            Trace("spring released");
            RemoveFromPath_194CC0(i, false);
            UnlinkMissing_196B00();
        }
        FreeEmptyPath_195848();
    }

    private void StartSprings_2380C0(WobbleState w)
    {
        w.RestQuat = LocalRotation;
        if (!_hasBox) LoadBox();
        var max = _hasBox ? _boxMax : Vector3.Zero;
        w.SpringBox = max;
        float r = GameMath.Ps2Sqrt(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(max.X, max.X), GameMath.Ps2Mul(max.Y, max.Y)), GameMath.Ps2Mul(max.Z, max.Z))); // 2026-12-13
        r = GameMath.Ps2Add(r, r); // 2026-12-13
        w.SettleDistance2 = GameMath.Ps2Mul(r, r); // 2026-12-13
    }

    private void SpringsReady_2380C0(WobbleState w)
    {
        _springRest_88 = true;
        StorePlace_23D168(this);
        if (_physics is { } ctrl && (ComponentMask & NoiseMask_309D80) == 0) ClearRigidBodyGravity_253A08(ctrl); // Amedo
        Trace($"springy body (k {WFloat(w.Args, 9)}, damping {WFloat(w.Args, 8)}, side {WFloat(w.Args, 10)}, box {w.SpringBox})");
    }

    private void SpringCorners_2396DC(WobbleState w, RigidBody body)
    {
        var b = w.SpringBox;
        float k = WFloat(w.Args, 9), d = WFloat(w.Args, 8), s = WFloat(w.Args, 10);
        float x2 = GameMath.Ps2Add(b.X, b.X), z2 = GameMath.Ps2Add(b.Z, b.Z); // 2026-12-13
        if (_storedPlace_F0 is { } stored) { stored.RotateAndTranslate_18AFA8(); stored.SyncPosition(); } // 2026-12-18
        var m = _storedSpace ?? LocalMatrix;
        var ax = new Vector3(m.M11, m.M12, m.M13);
        var ay = new Vector3(m.M21, m.M22, m.M23);
        var az = new Vector3(m.M31, m.M32, m.M33);
        var local = b;
        var corner = AlongAxis(AlongAxis(AlongAxis(m.Translation, ax, b.X), az, b.Z), ay, b.Y); // 2026-12-13
        body.LevelSpring_28A4F0(corner, local, k, d, s);
        local.Z = GameMath.Ps2Sub(local.Z, z2); // 2026-12-13
        corner = AlongAxis(corner, az, -z2); // 2026-12-13
        body.LevelSpring_28A4F0(corner, local, k, d, s);
        local.X = GameMath.Ps2Sub(local.X, x2); // 2026-12-13
        corner = AlongAxis(corner, ax, -x2); // 2026-12-13
        body.LevelSpring_28A4F0(corner, local, k, d, s);
        local.Z = GameMath.Ps2Add(local.Z, z2); // 2026-12-13
        corner = AlongAxis(corner, az, z2); // 2026-12-13
        body.LevelSpring_28A4F0(corner, local, k, d, s);
    }

    // 2026-12-13
    private static Vector3 AlongAxis(Vector3 from, Vector3 axis, float amount) =>
        new(GameMath.Ps2Add(from.X, GameMath.Ps2Mul(axis.X, amount)), GameMath.Ps2Add(from.Y, GameMath.Ps2Mul(axis.Y, amount)), GameMath.Ps2Add(from.Z, GameMath.Ps2Mul(axis.Z, amount)));

    private Vector3 SpringAnchor_193018(Attachment node)
    {
        if (node.Holder is not { Destroyed: false } holder) return node.SpringPoint;
        if (node.HolderExit != WholeBody && holder.HasExit(node.HolderExit)) return holder.ExitAnchor_293B70(node.HolderExit).Translation;
        var place = holder.Place; // 2026-12-13
        place.RotateAndTranslate_18AFA8(); // 2026-12-13
        return GameMath.Transform3(place.Matrix, node.SpringPoint); // 2026-12-13
    }

    private void UpdateSpring_194608(Attachment node, Matrix4x4 anchor)
    {
        var target = SpringAnchor_193018(node);
        var placed = node.Applied is { } r ? GameMath.Mul_18E5A0(r, anchor) : anchor; // 2026-12-14
        var own = placed.Translation; // 2026-12-13
        if (_physics?.Body is { } body)
        {
            var local = node.Applied is null && !node.ExitNode ? Vector3.Zero : GameMath.Transform3(body.Inverse, own); // 2026-12-13
            body.Spring_28A198(target, local, false, node.Length, node.Stiffness, node.Damping);
        }
        if (!node.Hang || node.Child is not { } beam) return; // Amedo
        // 2026-12-13
        var d = GameMath.Ps2Sub(target, own);
        float len = GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(d));
        float stretch = GameMath.Ps2Div(len, beam.BoxExtent.Z);
        var n = GameMath.Ps2Mul(d, GameMath.Ps2Div(1f, len));
        var c = GameMath.Ps2Cross(n, new Vector3(anchor.M11, anchor.M12, anchor.M13));
        if (MathF.Abs(GameMath.Ps2Sqrt(GameMath.LengthSquared_18AE00(c))) <= 5e-5f) return;
        c = GameMath.Ps2Mul(c, GameMath.InverseLength(c));
        var b = GameMath.Ps2Cross(n, c);
        n = GameMath.Ps2Mul(n, stretch);
        beam.GameMatrix = new Matrix4x4(b.X, b.Y, b.Z, 0f, c.X, c.Y, c.Z, 0f, n.X, n.Y, n.Z, 0f, own.X, own.Y, own.Z, placed.M44); // 2026-12-14
    }
}
