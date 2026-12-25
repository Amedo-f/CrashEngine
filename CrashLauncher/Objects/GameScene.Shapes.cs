using CrashEngine.Core;
using CrashEngine.Importer;
using System.Numerics;
using TwinVec4 = Twinsanity.TwinsanityInterchange.Common.Vector4;

namespace CrashLauncher;

// Amedo 2026-12-20
public sealed partial class GameScene : Scene
{
    private enum Shape { Cube, Plane, Ramp, Cylinder, Sphere, Cone, Capsule }

    private const int ShapeSides = 16;
    private const int SphereRings = 8;
    private const int CapsuleCapRings = 4;
    private const int ShapeTextureSize = 32;

    private sealed class ShapeMesh
    {
        public readonly List<Vector3> Positions = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> UVs = new();
        public readonly List<uint> Indices = new();

        public uint Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            Positions.Add(position); Normals.Add(normal); UVs.Add(uv);
            return (uint)(Positions.Count - 1);
        }

        public void Triangle(uint a, uint b, uint c)
        {
            var cross = Vector3.Cross(Positions[(int)b] - Positions[(int)a], Positions[(int)c] - Positions[(int)a]);
            if (cross.LengthSquared() < 1e-12f) return;
            var outward = Normals[(int)a] + Normals[(int)b] + Normals[(int)c];
            if (Vector3.Dot(cross, outward) < 0f) (b, c) = (c, b);
            Indices.Add(a); Indices.Add(b); Indices.Add(c);
        }

        public void Quad(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            uint i0 = Vertex(a, normal, new Vector2(0, 0)), i1 = Vertex(b, normal, new Vector2(1, 0));
            uint i2 = Vertex(c, normal, new Vector2(1, 1)), i3 = Vertex(d, normal, new Vector2(0, 1));
            Triangle(i0, i1, i2);
            Triangle(i0, i2, i3);
        }

        public void FlatTriangle(Vector3 normal, Vector3 a, Vector3 b, Vector3 c) =>
            Triangle(Vertex(a, normal, new Vector2(0, 0)), Vertex(b, normal, new Vector2(1, 0)), Vertex(c, normal, new Vector2(0, 1)));

        public void Lathe(IReadOnlyList<(float Y, float Radius, float NormalY, float NormalRadius)> rings)
        {
            uint first = (uint)Positions.Count;
            for (int j = 0; j < rings.Count; j++)
                for (int i = 0; i <= ShapeSides; i++)
                {
                    float angle = MathF.Tau * i / ShapeSides;
                    var (y, radius, ny, nr) = rings[j];
                    Vertex(new Vector3(radius * MathF.Cos(angle), y, radius * MathF.Sin(angle)),
                           Vector3.Normalize(new Vector3(nr * MathF.Cos(angle), ny, nr * MathF.Sin(angle))),
                           new Vector2((float)i / ShapeSides, (float)j / (rings.Count - 1)));
                }
            uint row = ShapeSides + 1;
            for (int j = 0; j + 1 < rings.Count; j++)
                for (uint i = 0; i < ShapeSides; i++)
                {
                    uint a = first + (uint)j * row + i, b = a + 1, c = a + row, d = c + 1;
                    Triangle(a, c, d);
                    Triangle(a, d, b);
                }
        }

        public void Disc(float y, float radius, float side)
        {
            var normal = new Vector3(0, side, 0);
            uint center = Vertex(new Vector3(0, y, 0), normal, new Vector2(0.5f, 0.5f));
            uint first = (uint)Positions.Count;
            for (int i = 0; i <= ShapeSides; i++)
            {
                float angle = MathF.Tau * i / ShapeSides;
                Vertex(new Vector3(radius * MathF.Cos(angle), y, radius * MathF.Sin(angle)), normal,
                       new Vector2(0.5f + 0.5f * MathF.Cos(angle), 0.5f + 0.5f * MathF.Sin(angle)));
            }
            for (uint i = 0; i < ShapeSides; i++) Triangle(center, first + i, first + i + 1);
        }
    }

    private static ShapeMesh BuildShape(Shape shape)
    {
        const float h = 0.5f;
        var m = new ShapeMesh();
        switch (shape)
        {
            case Shape.Cube:
                m.Quad(new Vector3( 1, 0, 0), new Vector3( h,-h,-h), new Vector3( h, h,-h), new Vector3( h, h, h), new Vector3( h,-h, h));
                m.Quad(new Vector3(-1, 0, 0), new Vector3(-h,-h, h), new Vector3(-h, h, h), new Vector3(-h, h,-h), new Vector3(-h,-h,-h));
                m.Quad(new Vector3( 0, 1, 0), new Vector3(-h, h,-h), new Vector3(-h, h, h), new Vector3( h, h, h), new Vector3( h, h,-h));
                m.Quad(new Vector3( 0,-1, 0), new Vector3(-h,-h, h), new Vector3(-h,-h,-h), new Vector3( h,-h,-h), new Vector3( h,-h, h));
                m.Quad(new Vector3( 0, 0, 1), new Vector3(-h,-h, h), new Vector3( h,-h, h), new Vector3( h, h, h), new Vector3(-h, h, h));
                m.Quad(new Vector3( 0, 0,-1), new Vector3( h,-h,-h), new Vector3(-h,-h,-h), new Vector3(-h, h,-h), new Vector3( h, h,-h));
                break;
            case Shape.Plane:
                m.Quad(new Vector3(0, 1, 0), new Vector3(-h, 0,-h), new Vector3(-h, 0, h), new Vector3( h, 0, h), new Vector3( h, 0,-h));
                break;
            case Shape.Ramp:
                m.Quad(new Vector3(0,-1, 0), new Vector3(-h,-h, h), new Vector3(-h,-h,-h), new Vector3( h,-h,-h), new Vector3( h,-h, h));
                m.Quad(new Vector3(0, 0,-1), new Vector3( h,-h,-h), new Vector3(-h,-h,-h), new Vector3(-h, h,-h), new Vector3( h, h,-h));
                m.Quad(Vector3.Normalize(new Vector3(0, 1, 1)), new Vector3(-h,-h, h), new Vector3( h,-h, h), new Vector3( h, h,-h), new Vector3(-h, h,-h));
                m.FlatTriangle(new Vector3( 1, 0, 0), new Vector3( h,-h, h), new Vector3( h,-h,-h), new Vector3( h, h,-h));
                m.FlatTriangle(new Vector3(-1, 0, 0), new Vector3(-h,-h, h), new Vector3(-h,-h,-h), new Vector3(-h, h,-h));
                break;
            case Shape.Cylinder:
                m.Lathe(new[] { (-h, h, 0f, 1f), (h, h, 0f, 1f) });
                m.Disc(h, h, 1f);
                m.Disc(-h, h, -1f);
                break;
            case Shape.Cone:
                m.Lathe(new[] { (-h, h, h, 1f), (h, 0f, h, 1f) });
                m.Disc(-h, h, -1f);
                break;
            case Shape.Sphere:
            {
                var rings = new List<(float, float, float, float)>();
                for (int j = 0; j <= SphereRings; j++)
                {
                    float phi = MathF.PI * j / SphereRings;
                    rings.Add((h * MathF.Cos(phi), h * MathF.Sin(phi), MathF.Cos(phi), MathF.Sin(phi)));
                }
                m.Lathe(rings);
                break;
            }
            case Shape.Capsule:
            {
                var rings = new List<(float, float, float, float)>();
                for (int j = 0; j <= CapsuleCapRings; j++)
                {
                    float phi = MathF.PI / 2f * j / CapsuleCapRings;
                    rings.Add((h + h * MathF.Cos(phi), h * MathF.Sin(phi), MathF.Cos(phi), MathF.Sin(phi)));
                }
                for (int j = 0; j <= CapsuleCapRings; j++)
                {
                    float phi = MathF.PI / 2f + MathF.PI / 2f * j / CapsuleCapRings;
                    rings.Add((-h + h * MathF.Cos(phi), h * MathF.Sin(phi), MathF.Cos(phi), MathF.Sin(phi)));
                }
                m.Lathe(rings);
                break;
            }
        }
        return m;
    }

    private static ObjectColliders.Kind ShapeCollider(Shape shape) => shape switch
    {
        Shape.Ramp => ObjectColliders.Kind.Wedge,
        Shape.Cylinder => ObjectColliders.Kind.Cylinder,
        Shape.Sphere => ObjectColliders.Kind.Sphere,
        Shape.Cone => ObjectColliders.Kind.Cone,
        Shape.Capsule => ObjectColliders.Kind.Capsule,
        _ => ObjectColliders.Kind.Box,
    };

    private void AddShape(Shape shape)
    {
        string name = shape.ToString();
        var chunkRoot   = Roots.FirstOrDefault(r => r.Has<ChunkSource>());
        var chunkSource = chunkRoot?.Get<ChunkSource>();
        if (chunkRoot is null || chunkSource?.Rm2 is null) { _browser.Log($"Add {name}: no level currently loaded."); return; }

        var mesh = BuildShape(shape);
        var pixels = new byte[ShapeTextureSize * ShapeTextureSize * 4];
        for (int p = 0; p < ShapeTextureSize * ShapeTextureSize; p++)
        {
            pixels[p * 4 + 0] = 127; pixels[p * 4 + 1] = 127; pixels[p * 4 + 2] = 127; pixels[p * 4 + 3] = 255;
        }
        var raw = new List<CrashEngine.Assets.RawSubmesh>
        {
            new CrashEngine.Assets.RawSubmesh
            {
                Positions = mesh.Positions.ToArray(), Normals = mesh.Normals.ToArray(), UVs = mesh.UVs.ToArray(),
                Indices   = mesh.Indices.ToArray(),
                DiffusePixelsRGBA = pixels, TexWidth = ShapeTextureSize, TexHeight = ShapeTextureSize,
                Name = name,
                CeAlphaBlend = false,
                CeUnlit = false,
            },
        };

        try
        {
            var rec = MeshDecoder.BakeExternalModelAsObject(Engine.Instance.GL, chunkSource.Rm2, chunkSource.MeshTables!,
                chunkSource.TexCache, chunkSource.GlobalRm2, raw, name, out string log);
            if (rec is null) { _browser.Log($"Add {name}: {log}"); return; }
            chunkSource.Transplants[rec.ObjectId] = MeshDecoder.ToTransplantRecord(rec);

            var section = FindInstanceSection(chunkRoot, chunkSource);
            if (section is null) { _browser.Log($"Add {name}: this level has no instances section to add to."); return; }

            var inst = NewInstance(new TwinVec4(0f, 0f, 0f, 1f), rec.ObjectId, null, NewShapeStateFlags);
            var newEntity = AddOrReuseInstance(section, inst, InstancesRoot(chunkRoot), chunkSource);
            SetObjectCollision(chunkSource, (ushort)rec.ObjectId, [ObjectColliders.Fit(ShapeCollider(shape), mesh.Positions, Vector3.One)], mesh.Positions);
            SelectClicked(newEntity, false);
            _browser.Log($"Add {name}: {log} Placed at the world origin (0,0,0) (StateFlags 0x{NewShapeStateFlags:X}: collision, visible, shadow, solid). " +
                         "Not on the Undo stack yet, but Delete Selected removes it normally. Save Chunk to keep it, then Build ISO + test.");
        }
        catch (Exception ex) { _browser.Log($"Add {name} failed: {ex.Message}"); }
    }
}
