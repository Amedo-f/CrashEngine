using Twinsanity.TwinsanityInterchange.Enumerations;
using Twinsanity.TwinsanityInterchange.Implementations.Base;
using Twinsanity.TwinsanityInterchange.Implementations.PS2;
using Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab;
using Twinsanity.TwinsanityInterchange.Interfaces.Items.RM.Code.AgentLab;
using CrashEngine.Core;

namespace CrashEngine.Runtime.AgentLab;

// Amedo 2026-09-27
public sealed partial class AgentLabWorld
{
    private readonly PickupAgent.Settings?[] _customPickups_3D1AA0 = new PickupAgent.Settings?[256]; // 2026-12-15
    private readonly List<KeyValuePair<ushort, ITwinBehaviourCommandPack>>?[] _customPickupPacks_3D1AB8 = new List<KeyValuePair<ushort, ITwinBehaviourCommandPack>>?[256]; // 2026-12-15
    private readonly List<ITwinBehaviourCommand>?[] _customPickupCommands_3D1AD0 = new List<ITwinBehaviourCommand>?[256]; // 2026-12-15
    private readonly bool[] _customPickupSet_30A720 = new bool[256]; // 2026-12-15
    private PS2BehaviourCommandsSequence? _customPickupIds_30A728; // 2026-12-15
    private readonly Dictionary<uint, PS2BehaviourCommandsSequence> _codeModels = new(); // Amedo 2026-12-15
    private readonly List<object> _sphere = new();
    private float _pickupClock;
    private int _pickupPhase;

    public RuntimeParticles? Particles { get; set; }
    public bool ClassicAku { get; set; } // Amedo 2026-10-04
    public float GoldenSeconds { get; set; } = 8f; // Amedo 2026-10-04
    public bool AkuTouchBreak { get; set; } // Amedo 2026-10-04
    public RuntimeSounds? Sounds { get => _sounds; set { _sounds = value; Oleg.Sounds_6F8.Player = value; } } // Amedo
    private RuntimeSounds? _sounds;
    public RuntimeMusic? Music { get; set; }
    public Screen.GameScreen? Screen { get => _screen; set { _screen = value; Oleg = NewOleg(value); if (value is not null) LoadLogo_173B60(); } } // Amedo
    private Screen.GameScreen? _screen;
    public Screen.Oleg.Oleg Oleg { get; private set; } // Amedo
    public int PickupFrame { get; private set; }
    public int WumpaPending { get => Oleg.WumpaPending_311; private set => Oleg.WumpaPending_311 = (byte)value; } // Amedo

    // Amedo
    private Screen.Oleg.Oleg NewOleg(Screen.GameScreen? screen)
    {
        var oleg = new Screen.Oleg.Oleg(screen?.Font, Progress, screen?.CodeTexts, screen?.Icons) { Game_3095C8 = this };
        if (screen is not null)
        {
            oleg.LanguageName_309758 = screen.DiscLanguage;
            AudioTrack_309754 = Math.Max(0, Array.FindIndex(PlaySettings.PalLanguages, l => string.Equals(l, screen.DiscLanguage, StringComparison.OrdinalIgnoreCase))); // Amedo
            oleg.ReadPicture = screen.ReadPicture;
        }
        var manager = new Game.SaveManager(oleg, SaveController_594, this, screen?.CodeTexts, SavesDirectory, screen?.IconFileSize ?? 0, Log); // Amedo
        Game.SaveCode.SetTexts_100600(); // Amedo
        SaveManager_309724 = manager; // Amedo
        oleg.Initialise_1700D8(Pad1, screen?.Font, screen?.Font, screen?.FrontendSounds, manager);
        oleg.SetUpParticles_16D368(screen?.ParticlePage_0); // Amedo
        oleg.Sounds_6F8.Player = _sounds;
        if (screen is not null) screen.Oleg = oleg;
        return oleg;
    }
    public int NowTicks => (int)Math.Round(Now * 9000.0);

    // 2026-12-14
    private void StepPickupSpin_11E4B8(TimeClock clock)
    {
        if (!clock.Running_00) return;
        _pickupClock = GameMath.Ps2Add(_pickupClock, GameMath.Ps2Mul(GameMath.CvtSW((int)clock.Advance_08), Clocks.SecondsPerClockUnit_3097E0));
        if (0.8f <= _pickupClock)
            while (0.8f <= _pickupClock) _pickupClock = GameMath.Ps2Sub(_pickupClock, 0.8f);
        float frames = GameMath.Ps2Mul(_pickupClock, 60f);
        PickupFrame = GameMath.Trunc(frames);
        PickupFrameFraction = frames - PickupFrame; // Amedo 2026-09-30
    }

    public float PickupFrameFraction { get; private set; } // Amedo 2026-09-30

    public int NextPickupPhase()
    {
        int p = _pickupPhase;
        _pickupPhase = p + 8 < 0x30 ? p + 8 : p - 0x28;
        return p;
    }

    // 2026-12-15
    public void SetUpCodeModels_171DB0(IEnumerable<PS2AnyTwinsanityRM2?> loaded, bool clear)
    {
        if (clear)
        {
            ClearCustomPickups_10A540();
            ClearCustomProjectiles_10C2D0();
        }
        _codeModels.Clear(); // Amedo 2026-12-15
        foreach (var rm in loaded) // Amedo 2026-12-15
        {
            var sec = rm?.GetItem<BaseTwinSection>((uint)Constants.LEVEL_CODE_SECTION)
                        ?.GetItem<BaseTwinSection>((uint)Constants.CODE_BEHAVIOUR_COMMANDS_SEQUENCES_SECTION);
            for (int i = 0; sec is not null && i < sec.GetItemsAmount(); i++)
                if (sec.GetItem(i) is PS2BehaviourCommandsSequence s && s.GetID() < 0xC8) _codeModels.TryAdd(s.GetID(), s);
        }
        for (uint id = 0; id < 0xC8; id++)
        {
            if (!_codeModels.TryGetValue(id, out var model)) continue;
            if (model.Key == ITwinBehaviourCommandsSequence.InstanceType.Pickup) SetUpCustomPickup_10A410(model);
            else if (model.Key == ITwinBehaviourCommandsSequence.InstanceType.Projectile) SetUpCustomProjectile_10C448(model);
        }
    }

    // 2026-12-15
    private void SetUpCustomPickup_10A410(PS2BehaviourCommandsSequence model)
    {
        int slot = model.IndexInGlobalStorage;
        _customPickupPacks_3D1AB8[slot] = model.BehaviourPacks;
        _customPickupCommands_3D1AD0[slot] = model.Commands;
        _customPickups_3D1AA0[slot] = new PickupAgent.Settings(1f, 1f, 1f, 1f, 0u);
        RunCustomPickupCommand_1094A0(slot);
        if (_customPickupSet_30A720[slot]) return;
        _customPickupSet_30A720[slot] = true;
        _customPickupIds_30A728 = model;
    }

    // 2026-12-15
    private void RunCustomPickupCommand_1094A0(int slot)
    {
        NextPickupPhase();
        if (_customPickupCommands_3D1AD0[slot] is not { Count: > 0 } commands || commands[0] is not PS2BehaviourCommand cmd) return;
        if (cmd.CommandIndex == 539) SetPickup_123998(cmd, slot);
        else Unimplemented("command", cmd.CommandIndex, CommandName(cmd.CommandIndex));
    }

    // 2026-12-15
    private void SetPickup_123998(PS2BehaviourCommand cmd, int slot)
    {
        if (_customPickups_3D1AA0[slot] is not { } s) return;
        var a = cmd.Arguments;
        uint W(int i) => i < a.Count ? a[i] : 0u;
        float r = BitConverter.UInt32BitsToSingle(W(0));
        _customPickups_3D1AA0[slot] = new PickupAgent.Settings(r, GameMath.Ps2Mul(r, r), BitConverter.UInt32BitsToSingle(W(1)),
            BitConverter.UInt32BitsToSingle(W(2)), (s.Flags & ~0x7FFu) | (W(3) & 0x7FFu));
    }

    // 2026-12-15
    private void ClearCustomPickups_10A540()
    {
        for (int slot = 0; slot < 5; slot++)
        {
            _customPickups_3D1AA0[slot] = null;
            _customPickupPacks_3D1AB8[slot] = null;
            _customPickupCommands_3D1AD0[slot] = null;
            _customPickupSet_30A720[slot] = false;
        }
    }

    // 2026-12-15
    public bool PickupStateOfId_11EA58(ref ushort id)
    {
        var packs = _customPickupIds_30A728?.BehaviourPacks;
        for (ushort i = 0; i < 10; i++)
            if (packs is not null && i < packs.Count && packs[i].Key == id)
            {
                id = i;
                return true;
            }
        return false;
    }

    public PickupAgent.Settings PickupSettings(int slot) => _customPickups_3D1AA0[slot] ?? default; // 2026-12-15

    public IReadOnlyList<ITwinBehaviourCommand>? PickupPack(int slot, int state) => _customPickupPacks_3D1AB8[slot] is { } packs && state < packs.Count ? packs[state].Value.Commands : null; // 2026-12-15

    public void PickUpWumpa(AgentLabAgent source, int n)
    {
        source.TakeCrateWumpa_122550(n); // Amedo
        WumpaPending = (WumpaPending + n) & 0xFF;
        Log?.Invoke($"[AgentLab {Now:0.00}s] wumpa {(n < 0 ? "" : "+")}{n} by {source.Entity.Name} (pending {WumpaPending})");
    }

    // Amedo 2026-10-04
    public void PickUpHealth_11A270(AgentLabAgent source)
    {
        if (PlayerCharacter is not { } c) return;
        int hp = c.HitPoints + 1;
        if (4 <= hp)
        {
            if (!c.Invincible) Music?.GoldenStart_269818();
            c.SetInvincible(1);
            hp = 3;
        }
        c.HitPoints = hp;
        Log?.Invoke($"[AgentLab {Now:0.00}s] health +1 by {source.Entity.Name} -> {hp}{(c.Invincible ? " (invincible)" : "")}");
    }
}
