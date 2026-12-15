using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.AgentLab;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-10-06
public sealed partial class AgentLabWorld
{
    private readonly ProjectileAgent.Settings?[] _customProjectiles_3D1AE8 = new ProjectileAgent.Settings?[256]; // 2026-12-15
    private readonly List<KeyValuePair<ushort, ITwinBehaviourCommandPack>>?[] _customProjectilePacks_3D1B10 = new List<KeyValuePair<ushort, ITwinBehaviourCommandPack>>?[256]; // 2026-12-15
    private readonly List<ITwinBehaviourCommand>?[] _customProjectileCommands_3D1B38 = new List<ITwinBehaviourCommand>?[256]; // 2026-12-15
    private readonly bool[] _customProjectileSet_3D1B60 = new bool[256]; // 2026-12-15
    private PS2BehaviourCommandsSequence? _customProjectileIds_30A72C; // 2026-12-15

    // 2026-12-15
    private void SetUpCustomProjectile_10C448(PS2BehaviourCommandsSequence model)
    {
        int slot = model.IndexInGlobalStorage;
        _customProjectilePacks_3D1B10[slot] = model.BehaviourPacks;
        _customProjectileCommands_3D1B38[slot] = model.Commands;
        _customProjectiles_3D1AE8[slot] = new ProjectileAgent.Settings(10f, 0f, 0f, 0f, 0f, 0f, 0u);
        if (model.Commands is { Count: > 0 } && model.Commands[0] is PS2BehaviourCommand cmd)
        {
            if (cmd.CommandIndex == 540) SetProjectile_129490(cmd, slot);
            else Unimplemented("command", cmd.CommandIndex, CommandName(cmd.CommandIndex));
        }
        if (_customProjectileSet_3D1B60[slot]) return;
        _customProjectileSet_3D1B60[slot] = true;
        _customProjectileIds_30A72C = model;
    }

    // 2026-12-15
    private void SetProjectile_129490(PS2BehaviourCommand cmd, int slot)
    {
        if (_customProjectiles_3D1AE8[slot] is not { } s) return;
        var a = cmd.Arguments;
        uint W(int i) => i < a.Count ? a[i] : 0u;
        float F(int i) => BitConverter.UInt32BitsToSingle(W(i));
        uint f = W(0);
        float time = s.HomingTime, turn = s.Turn, turnScale = s.TurnScale, gravity = s.Gravity;
        uint flags = s.Flags;
        if ((f & 0x20) != 0)
        {
            if (AgentLabAgent.TaggedVariable_209270(W(5), out gravity))
            {
                Unimplemented("command", 540, "a property's value for the gravity (0x2618B8) on the set-up node");
                gravity = 0f;
            }
            flags |= ProjectileAgent.Gravity;
        }
        if ((f & 0x10) != 0)
        {
            turn = F(2);
            turnScale = F(3);
            flags |= ProjectileAgent.Homing;
        }
        if ((f & 0x40) != 0)
        {
            time = F(4);
            flags |= ProjectileAgent.HomingTimed;
        }
        if ((f & 0x80) != 0) flags |= ProjectileAgent.CharacterGun;
        _customProjectiles_3D1AE8[slot] = new ProjectileAgent.Settings(s.Scale, F(1), time, turn, turnScale, gravity, flags);
    }

    // 2026-12-15
    private void ClearCustomProjectiles_10C2D0()
    {
        for (int slot = 0; slot < 9; slot++)
        {
            _customProjectiles_3D1AE8[slot] = null;
            _customProjectilePacks_3D1B10[slot] = null;
            _customProjectileCommands_3D1B38[slot] = null;
            _customProjectileSet_3D1B60[slot] = false;
        }
    }

    // 2026-12-15
    public uint ProjectileStateOfId_11EED8(ref ushort id)
    {
        var packs = _customProjectileIds_30A72C?.BehaviourPacks;
        for (ushort state = 0; state < 13; state++)
            if (packs is not null && state < packs.Count && packs[state].Key == id)
            {
                id = state;
                return 1;
            }
        return 0;
    }

    public ProjectileAgent.Settings ProjectileSettings(int slot) => _customProjectiles_3D1AE8[slot] ?? default; // 2026-12-15

    public IReadOnlyList<ITwinBehaviourCommand>? ProjectilePack(int slot, int state) => _customProjectilePacks_3D1B10[slot] is { } packs && state < packs.Count ? packs[state].Value.Commands : null; // 2026-12-15
}
