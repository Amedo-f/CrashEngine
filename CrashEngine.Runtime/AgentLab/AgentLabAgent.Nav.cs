using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-05
public sealed partial class AgentLabAgent
{
    private void FocusNearNav_113150(uint arg0)
    {
        int code = (int)(arg0 & 0xFF);
        var target = code == SourceNone ? World.Player : Participant(code);
        if (target is null) return;
        var place = target.Place; // 2026-12-13
        place.SyncPosition(); // 2026-12-13
        var pos = new Vector3(place.Position.X, place.Position.Y, place.Position.Z); // 2026-12-13
        var node = target.Chunk.Nav.Nearest_23BC80(pos, out _, 0, 0x10); // 2026-12-14
        if (node is null) pos.Z = GameMath.Ps2Add(pos.Z, 0.1f); // 2026-12-13
        else if ((node.Flags & 4) != 0 || GameMath.Ps2Distance(node.Position, pos) < 30f) pos = new Vector3(node.Position.X, GameMath.Ps2Add(node.Position.Y, 0.5f), node.Position.Z); // 2026-12-13
        FocusAt(pos);
    }

    private void PointToward_214CD0(uint w, float distance)
    {
        int dst = (int)(w & 0xFF), from = (int)((w >> 8) & 0xFF), to = (int)((w >> 16) & 0xFF);
        Vector3 a;
        if (CodeObject(from) is { } fromObj) a = fromObj.SyncedPlacePosition(); // 2026-12-18
        else if (!CodePosition(from, out a) && ((w >> 24) & 0xF) == 2) a = SyncedPlacePosition(); // 2026-12-18
        Vector3 b;
        if (CodeObject(to) is { } toObj) b = toObj.SyncedPlacePosition(); // 2026-12-18
        else CodePosition(to, out b);
        var d = GameMath.Ps2Sub(b, a); // 2026-12-18
        var p = GameMath.Ps2Add(a, GameMath.Ps2Mul(GameMath.Ps2Mul(d, GameMath.InverseLength(d)), distance)); // 2026-12-18
        Trace($"point toward 0x{to:X2} from 0x{from:X2}: {a} -> {p} into 0x{dst:X2}");
        SetCodePosition(dst, p);
    }

    private float NavDistance_225450()
    {
        var pos = SyncedPlacePosition(); // 2026-12-18
        if (Chunk.Nav.NearestIndex_23BBB8(pos, out _) is not { } node) return 1e30f; // 2026-12-14
        float d = GameMath.Ps2Sub(GameMath.Ps2Sqrt(GameMath.Ps2DistanceSq(node.Position, pos)), node.Radius); // 2026-12-18
        float d2 = GameMath.Ps2Mul(d, d); // 2026-12-18
        Trace($"nav distance² {d2:0.##} (node {node.Id} at {node.Position} r {node.Radius:0.##}, {Chunk.Nav.Nodes.Count} nodes)");
        return d2;
    }

    private bool PartnerDead_128C00()
    {
        if (World.PlayerSlot_570(1)?.OwnCharacter is not { Dead: true }) return false;
        int slot = (int)(World.Progression >> 8) & 0xF;
        return slot != 6 && World.PlayerSlot_570(slot)?.OwnCharacter is { Dead: false };
    }

    // Amedo
    private void LinkToNearestPoint_219BE8()
    {
        var me = SyncedPlacePosition(); // 2026-12-18
        if (Chunk.Nav?.Nearest_23BAF8(me) is not { } node) return;
        if (!(GameMath.Ps2DistanceSq(me, node.Position) < 100f)) return; // 2026-12-18
        AttachmentsOf_196E20(); // Amedo
        if (AttachToAiPosition_196008(node)) Trace($"AI position {node.Index} rides on me");
    }

    private void ReleaseCharacter_122610() => (OwnCharacter ?? World.PlayerCharacter)?.Release_132FB0();

    // Amedo 2026-10-06
    private void DismissCharacter_1229F8(uint slot)
    {
        if (slot == 6 || World.PlayerSlot_570((int)slot) is not { Destroyed: false } who || who.Places is not { } places) return; // Amedo
        Trace($"dismiss character {who.Entity.Name} (slot {slot}): asleep (0x198288)");
        places.KeepLoaded_197E98(World);
        who.Sleep_197508();
    }

    private void Revive_122D08()
    {
        if ((OwnCharacter ?? World.PlayerCharacter) is { } c) c.State70 &= ~Character.CharacterController.DeadFlag;
    }

    private void WarpToPlayerChunk_11A928()
    {
        if (OwnCharacter is null || World.Player is not { } player) return; // 2026-12-13
        player.Place.SyncPosition(); // 2026-12-13
        if (ReferenceEquals(Chunk, player.Chunk)) return; // 2026-12-13
        if (World.ChunkLink_1F1CC0?.Invoke(Chunk, player.Chunk) is not { Wall: { } wall } link || (link.Flags & Streaming.StreamLink.TargetReady) == 0) return;
        float mx = 0f, my = 0f, mz = 0f; // 2026-12-13
        for (int i = 0; i < 4; i++) // 2026-12-13
        {
            mx = GameMath.Ps2Add(mx, wall.Corners[i].X); // 2026-12-13
            my = GameMath.Ps2Add(my, wall.Corners[i].Y); // 2026-12-13
            mz = GameMath.Ps2Add(mz, wall.Corners[i].Z); // 2026-12-13
        }
        mx = GameMath.Ps2Mul(mx, 0.25f); // 2026-12-13
        my = GameMath.Ps2Mul(my, 0.25f); // 2026-12-13
        mz = GameMath.Ps2Mul(mz, 0.25f); // 2026-12-13
        var pos = new Vector3(GameMath.Ps2Add(GameMath.Ps2Mul(wall.Plane.X, 0.5f), mx), GameMath.Ps2Add(GameMath.Ps2Mul(wall.Plane.Y, 0.5f), my), // 2026-12-13
                              GameMath.Ps2Add(GameMath.Ps2Mul(wall.Plane.Z, 0.5f), mz)); // 2026-12-13
        SetLocalPosition(pos); // 2026-12-13
        KeepWarp(pos);
        Trace($"warp to the {player.Chunk.Name} wall at {pos}");
    }
}
