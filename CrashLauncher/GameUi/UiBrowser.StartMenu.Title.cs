using System.Numerics;
using CrashEngine.Runtime.AgentLab;
using CrashEngine.Runtime.Character;
using CrashEngine.Runtime.Screen;
using CrashEngine.Runtime.Screen.Oleg;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private const string UiTitleScreenKey = "title";

    private sealed class UiTitlePreview(OlegUi oleg) : IOlegGame
    {
        public GameTexts? Texts;
        public int GameMode => AgentLabWorld.ModeTitle;
        public int AutosaveState => 0;
        public bool Vibration_30971C { get; set; } = true;
        public Vector2 ScreenOffset_309728 { get; set; }
        public float SoundLevel_1E60A8(int group) => 1f;
        public void SetSoundLevel_1E5FE8(float level, int group) { }
        public int OutputMode_309AC8 => 1;
        public void SetOutputMode_1E6190(int mode) { }
        public CharacterPad? Pad_34 => null;
        public void RequestMovie_17B868(int fadeTicks, int movie) { }
        public bool RequestGallery_17BBD0(int fadeTicks, string path, int first, int last) => false;
        public bool RequestRestart_17B640(int kind) => false;
        public bool QuitToTitle_17B828() => false;
        public bool DisableAutosave_17BCB0() => false;
        public bool SaveFromPause_17BF88() => false;
        public bool LoadFromPause_17BDD8() => false;
        public bool NewGame_17BEB0() => false;

        public void QueuePressStart(OverlayQueue overlay) => AgentLabWorld.QueuePressStart(overlay, oleg.Font_394, Texts ?? oleg.CodeTexts_309770);

        public void Draw_177908(OverlayQueue overlay)
        {
            QueuePressStart(overlay);
            oleg.Draw_17A0B8(overlay);
        }
    }

    private UiTitlePreview? _menuTitle;

    private void ShowUiTitleScreen(OlegUi oleg)
    {
        _menuTitle = new UiTitlePreview(oleg) { Texts = _menuTitle?.Texts };
        oleg.Game_3095C8 = _menuTitle;
        oleg.Hide_259BC0(ulong.MaxValue, 0, 0);
    }

    private UiMenuElement? UiTitleElement(OlegUi oleg, OverlayQueue overlay)
    {
        if (!ReferenceEquals(oleg.Game_3095C8, _menuTitle) || _menuTitle is null) return null;
        overlay.Begin(1f);
        _menuTitle.QueuePressStart(overlay);
        overlay.DrawOverlay_19B120();
        if (overlay.Items.Count == 0) return null;
        var texts = _menuTitle.Texts ?? oleg.CodeTexts_309770;
        var element = new UiMenuElement
        {
            Source = _menuTitle,
            TextLine = AgentLabWorld.PressStartText,
            Text = texts?[AgentLabWorld.PressStartText] ?? "",
            Min = new Vector2(float.MaxValue),
            Max = new Vector2(float.MinValue),
        };
        element.Name = element.Text.Replace('~', ' '); // Amedo 2026-12-23
        foreach (var item in overlay.Items) Grow(element, item);
        return element;
    }
}
