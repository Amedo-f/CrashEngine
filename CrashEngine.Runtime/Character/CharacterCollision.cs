using System.Numerics;
using CrashEngine.Core;
using CrashEngine.Runtime.Physics;

namespace CrashEngine.Runtime.Character;

// 2026-12-08
public static class ContactKind
{
    public const uint Hull = 0x1;
    public const uint Triangle = 0x2;
    public const uint PushedOut = 0x4;
    public const uint Ridden = 0x8;
    public const uint Touched = 0x10;
    public const uint StoodOn = 0x20;
    public const uint Ground = 0x40;
    public const uint NoPush = 0x80;
    public const uint PushRefused = 0x100;
    public const uint Marked = 0x200;
    public const uint PushShared = 0x400;
    public const uint SphereBit = 0x800;
    public const uint Sphere = Hull | SphereBit;
    public const uint ProbeStart = 0x1000;
    public const uint KeptBits = Hull | Triangle | Touched | StoodOn | Ground | SphereBit;
}

// 2026-12-08
public sealed class PlaneSet
{
    public int Count_0;
    public Vector4[] Planes_4 = [];

    // Amedo 2026-12-08
    public Vector4[] Reserve(int count)
    {
        if (Planes_4.Length < count) Planes_4 = new Vector4[count];
        return Planes_4;
    }
}

// 2026-12-08
public sealed class Contact
{
    public readonly PlaneSet Space_0 = new();
    public object? Instance_8;
    public int HullIndex_C;
    public uint Kind_10;
    public int Outside_14;
    public Vector4 Point_20;
    public Vector4 Sphere_30;
    public Vector4 SpherePush_40;
}

// 2026-12-08
public sealed class ContactList
{
    public const int MostContacts = 32;

    public readonly Contact[] Contacts_0 = NewContacts();
    public readonly CollisionWorld.Triangle[] Triangles_A00 = new CollisionWorld.Triangle[MostContacts];
    public int Count_1200;

    // Amedo 2026-12-08
    private static Contact[] NewContacts()
    {
        var contacts = new Contact[MostContacts];
        for (int index = 0; index < contacts.Length; index++) contacts[index] = new Contact();
        return contacts;
    }
}

// 2026-12-08
public sealed partial class CharacterCollision
{
    public MinMaxBox Box_0;
    public readonly ContactList Solid_20 = new();
    public readonly ContactList Others_1230 = new();

    public CharacterCollision() => BeginContacts_287FC0(); // Amedo 2026-12-08

    // 2026-12-08
    public void BeginContacts_287FC0()
    {
        Solid_20.Count_1200 = 0;
        Others_1230.Count_1200 = 0;
        foreach (var contact in Solid_20.Contacts_0) contact.Point_20 = GameMath.DefaultBoxMin_3234D0;
    }

    // 2026-12-08
    private static float PlaneDistance(in Vector4 plane, in Vector3 point) =>
        GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Add(GameMath.Ps2Mul(plane.X, point.X), GameMath.Ps2Mul(plane.Y, point.Y)), GameMath.Ps2Mul(plane.Z, point.Z)), plane.W);

    // 2026-12-08
    public static bool PointInsidePlanes_2879A8(float margin, PlaneSet set, in Vector3 point, ref int outside)
    {
        var planes = set.Planes_4;
        int hint = outside;
        if (hint >= 0 && hint < set.Count_0 && margin <= PlaneDistance(planes[hint], point)) return false;
        int count = set.Count_0;
        for (int index = 0; index < count; index++)
        {
            if (!(margin <= PlaneDistance(planes[index], point))) continue;
            outside = index;
            return false;
        }
        return true;
    }

    // 2026-12-08
    public bool PointInsideSolidContact_283D08(float margin, in Vector3 point, uint mask)
    {
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & mask) != 0) continue;
            if (PointInsidePlanes_2879A8(margin, contact.Space_0, point, ref contact.Outside_14)) return true;
        }
        return false;
    }

    // 2026-12-08
    public int CountContactsContaining_283E50(float margin, in Vector3 point, uint mask)
    {
        int count = 0;
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & mask) != 0) continue;
            if (PointInsidePlanes_2879A8(margin, contact.Space_0, point, ref contact.Outside_14)) count++;
        }
        return count;
    }

    // 2026-12-08
    public static bool PushOutOfSpace_283508(PlaneSet space, in Vector3 point, out Vector3 push)
    {
        const float InFront = -5e-05f;
        float least = 1e30f;
        int nearest = -1;
        var planes = space.Planes_4;
        int count = space.Count_0;
        for (int index = 0; index < count; index++)
        {
            float distance = PlaneDistance(planes[index], point);
            if (InFront < distance)
            {
                nearest = -1;
                break;
            }
            distance = -distance;
            if (!(distance < least)) continue;
            least = distance;
            nearest = index;
        }
        if (nearest < 0)
        {
            push = Vector3.Zero;
            return false;
        }
        var plane = planes[nearest];
        push = new Vector3(GameMath.Ps2Mul(plane.X, least), GameMath.Ps2Mul(plane.Y, least), GameMath.Ps2Mul(plane.Z, least));
        return true;
    }

    // 2026-12-08
    public static bool PushOutOfSpaceAgain_287988(PlaneSet space, in Vector3 point, out Vector3 push) => PushOutOfSpace_283508(space, point, out push);

    // 2026-12-08
    public static int ClipSegmentToSpace_283328(PlaneSet space, in Vector3 start, in Vector3 end, out Vector3 entry, out Vector4 plane)
    {
        const float OnPlane = 5e-05f;
        const float Outside = 1e-05f;
        entry = default; // Amedo 2026-12-08
        plane = default; // Amedo 2026-12-08
        var from = start;
        var to = end;
        var planes = space.Planes_4;
        int index = 0;
        while (index < space.Count_0 && GameMath.PlaneSide_18D240(OnPlane, planes[index], new Vector4(from, 1f)) != 1) index++;
        if (index == space.Count_0) return 2;
        for (index = 0; index < space.Count_0; index++)
        {
            var clip = planes[index];
            bool fromOutside = Outside < PlaneDistance(clip, from);
            bool toOutside = Outside < PlaneDistance(clip, to);
            if (fromOutside)
            {
                if (toOutside) return 0;
                HullQueries.Clip_1FC378(clip, from, to, out var crossing);
                plane = clip;
                from = crossing;
            }
            else if (toOutside)
            {
                HullQueries.Clip_1FC378(clip, from, to, out var crossing);
                to = crossing;
            }
        }
        entry = from;
        return 1;
    }

    // 2026-12-08
    public void MarkInstanceContact_287E90(object? instance, int after, uint bits)
    {
        int count = Solid_20.Count_1200;
        for (int index = 0; index < count; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & ContactKind.Hull) != 0 && ReferenceEquals(contact.Instance_8, instance) && 0 <= index + after && // Amedo 2026-12-08
                index + after < count && ReferenceEquals(Solid_20.Contacts_0[index + after].Instance_8, instance))
            {
                Solid_20.Contacts_0[index + after].Kind_10 |= bits;
                return;
            }
            count = Solid_20.Count_1200;
        }
    }

    // 2026-12-08
    public int MarkSphereContactBelow_287F20()
    {
        for (int index = 0; index < Solid_20.Count_1200; index++)
        {
            var contact = Solid_20.Contacts_0[index];
            if ((contact.Kind_10 & ContactKind.SphereBit) == 0 || !(contact.SpherePush_40.Y < 0f)) continue;
            contact.Kind_10 |= ContactKind.Marked;
            return index;
        }
        return -1;
    }

    // 2026-12-08
    public void ClearContactMarks_287F88()
    {
        for (int index = 0; index < Solid_20.Count_1200; index++) Solid_20.Contacts_0[index].Kind_10 &= ContactKind.KeptBits;
    }
}
