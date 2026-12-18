using System.Numerics;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo
public sealed class InstancePlace
{
    public Vector4 Rotation; // 2026-12-07
    public Vector4 Position; // 2026-12-07
    public string? Chunk;
    public uint Flags;

    // Amedo 2026-12-07
    public Matrix4x4 Matrix
    {
        get
        {
            var place = new PlaceTransform().Construct_18AE40();
            place.TurnTo(Rotation);
            place.MoveTo(Position);
            return place.Rebuilt();
        }
    }

    public InstancePlace Copy() => new() { Rotation = Rotation, Position = Position, Chunk = Chunk, Flags = Flags }; // 2026-12-07

    // 2026-12-06
    public void Assign_195218(InstancePlace other)
    {
        Rotation = other.Rotation; // 2026-12-07
        Position = other.Position; // 2026-12-07
        Flags = other.Flags;
        Chunk = other.Chunk;
    }
}

// Amedo
public sealed class InstancePlaces
{
    public string? Chunk;
    public readonly List<InstancePlace> Entries = new(8);

    // Amedo
    public static InstancePlaces Construct_198068(AgentLabAgent who, WorldChunk chunk)
    {
        var p = new InstancePlaces { Chunk = chunk.Name };
        p.Entries.Add(who.PlaceOf_195398(chunk, 0));
        return p;
    }

    // Amedo
    public int KeepLoaded_197E98(AgentLabWorld world)
    {
        Entries.RemoveAll(e => world.ChunkNamed_1F0F58(e.Chunk) is not { } c || world.Unloading_1F0F58(c));
        return Entries.Count;
    }

    // Amedo
    public int DropInChunk_197FA0(AgentLabWorld world, WorldChunk? chunk)
    {
        Entries.RemoveAll(e => ReferenceEquals(world.ChunkNamed_1F0F58(e.Chunk), chunk));
        return Entries.Count;
    }

    // Amedo
    public void Add_198130(AgentLabWorld world, (Vector4 Position, Vector4 Rotation) standIn, WorldChunk chunk)
    {
        KeepLoaded_197E98(world);
        DropInChunk_197FA0(world, chunk);
        Entries.Add(new InstancePlace { Rotation = standIn.Rotation, Position = standIn.Position, Chunk = chunk.Name }); // 2026-12-07
    }

    // Amedo
    public InstancePlace? FindIn_1982C0(AgentLabWorld world, WorldChunk? chunk) // 2026-12-17
    {
        InstancePlace? found = null;
        foreach (var e in Entries)
            if (ReferenceEquals(world.ChunkNamed_1F0F58(e.Chunk), chunk)) found = e;
        return found;
    }
}
