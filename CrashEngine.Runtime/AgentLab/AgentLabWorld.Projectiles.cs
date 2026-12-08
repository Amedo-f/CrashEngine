using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.AgentLab;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-06
public sealed partial class AgentLabWorld
{
    private readonly Dictionary<int, PS2BehaviourCommandsSequence?> _projectileSequences = new();
    private readonly Dictionary<int, ProjectileAgent.Settings> _projectileSettings = new();

    private PS2BehaviourCommandsSequence? ProjectileSequence(int global)
    {
        if (_projectileSequences.TryGetValue(global, out var found)) return found;
        found = null;
        foreach (var rm in AllRm2())
        {
            var sec = rm?.GetItem<BaseTwinSection>((uint)Constants.LEVEL_CODE_SECTION)
                        ?.GetItem<BaseTwinSection>((uint)Constants.CODE_BEHAVIOUR_COMMANDS_SEQUENCES_SECTION);
            for (int i = 0; sec is not null && i < sec.GetItemsAmount(); i++)
                if (sec.GetItem(i) is PS2BehaviourCommandsSequence s && s.Key == ITwinBehaviourCommandsSequence.InstanceType.Projectile
                    && s.IndexInGlobalStorage == global)
                {
                    found = s;
                    break;
                }
            if (found is not null) break;
        }
        if (found is not null) _projectileSequences[global] = found; // Amedo 2026-11-28
        return found;
    }

    public ProjectileAgent.Settings ProjectileSettings_10C448(int global)
    {
        if (_projectileSettings.TryGetValue(global, out var s)) return s;
        float speed = 0f, time = 0f, turnH = 0f, turnV = 0f, gravity = 0f;
        uint flags = 0;
        if (ProjectileSequence(global) is { } seq)
            foreach (var c in seq.Commands)
            {
                if (c is not PS2BehaviourCommand cmd || cmd.CommandIndex != 540) continue;
                var a = cmd.Arguments;
                uint W(int i) => i < a.Count ? a[i] : 0u;
                float F(int i) => BitConverter.UInt32BitsToSingle(W(i));
                uint f = W(0);
                speed = F(1);
                if ((f & 0x20) != 0)
                {
                    uint g = W(5);
                    gravity = ((g >> 1) & 3) == 2 && (g & 1) == 0 ? BitConverter.Int32BitsToSingle((int)(g & ~7u)) : 0f;
                    flags |= ProjectileAgent.Gravity;
                }
                if ((f & 0x10) != 0)
                {
                    turnH = F(2);
                    turnV = F(3);
                    flags |= ProjectileAgent.Homing;
                }
                if ((f & 0x40) != 0)
                {
                    time = F(4);
                    flags |= ProjectileAgent.HomingTimed;
                }
                if ((f & 0x80) != 0) flags |= ProjectileAgent.CharacterGun;
            }
        s = new(10f, speed, time, turnH, turnV, gravity, flags);
        if (_projectileSequences.ContainsKey(global)) _projectileSettings[global] = s; // Amedo 2026-11-28
        return s;
    }

    public IReadOnlyList<ITwinBehaviourCommand>? ProjectilePack(int global, int state)
    {
        if (ProjectileSequence(global) is not { } seq) return null;
        ushort id = (ushort)(ProjectileAgent.FirstId + state * 2);
        foreach (var kv in seq.BehaviourPacks)
            if (kv.Key == id) return kv.Value.Commands;
        return null;
    }
}
