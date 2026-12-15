using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-12-06
public sealed partial class AgentLabAgent
{
    private int ValueOf(uint word) =>
        (word & 6) != 0 ? 0 : (word & 1) != 0 ? Var((int)(word >> 3)) : (int)word >> 3;

    private float FloatValueOf(uint word) => TaggedVariable_209270(word, out float value) ? FloatVar((int)(word >> 3)) : value; // 2026-12-15

    // 2026-12-15
    internal static bool TaggedVariable_209270(uint word, out float value)
    {
        value = ((word >> 1) & 3) != 2 ? 0f : BitConverter.Int32BitsToSingle((int)(word & ~7u));
        return ((word >> 1) & 3) == 2 && (word & 1) != 0;
    }

    // Amedo
    private int AngleValue_209320(uint word)
    {
        if (((word >> 1) & 3) != 1) return GameMath.FromValue_11BFA0(0f, 0);
        if ((word & 1) == 0) return GameMath.FromValue_11BFA0(BitConverter.UInt32BitsToSingle(word & ~7u), 0);
        return AngleVariable_261778((int)(word >> 3));
    }

    private int Var(int index) => ParamInt_2619D8(index);
    private float FloatVar(int index) => FloatProp_2618B8(index);

    internal int ParamInt_2619D8(int index) => ParamInt_2619D8(Instance, GameObject, index); // Amedo 2026-12-12

    // Amedo 2026-12-12
    internal static int ParamInt_2619D8(CrashEngine.Importer.InstanceData instance, Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.PS2AnyObject? gameObject, int index)
    {
        var p = instance.Source.ParamList3;
        int count = p?.Count ?? 0;
        if (index < count) return (int)p![index];
        var d = gameObject?.InstIntegers;
        int k = index - count;
        return d is not null && k < d.Count ? (int)d[k] : 0;
    }

    private float FloatProp_2618B8(int index)
    {
        var own = Instance.Source.ParamList2;
        int count = own?.Count ?? 0;
        if (index < count) return FloatParams is { } runtime && index < runtime.Length ? runtime[index] : own![index];
        var defaults = GameObject?.InstFloats;
        int k = index - count;
        return defaults is not null && k < defaults.Count ? defaults[k] : 0f;
    }

    // Amedo
    private int AngleVariable_261778(int index)
    {
        var own = Instance.Source.ParamList1;
        int count = own?.Count ?? 0;
        if (index < count) return index < HolderTaggedCount_13E630() ? (int)own![index] : GameMath.FromValue_11BFA0(GameMath.Ps2Mul((int)own![index], GameMath.UnitToRad), 0); // 2026-12-06
        var defaults = GameObject?.InstFlags;
        int k = index - count;
        return GameMath.FromValue_11BFA0(defaults is not null && k < defaults.Count ? BitConverter.UInt32BitsToSingle(defaults[k]) : 0f, 0);
    }

    // 2026-12-06
    private int HolderTaggedCount_13E630() => GameObject?.Type switch
    {
        Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Character => 9,
        Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Creature => 1,
        Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.ITwinObject.ObjectType.Grabbable => 1,
        _ => 0,
    };
}
