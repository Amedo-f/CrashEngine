using System.Reflection;
using ImGuiNET;
using OlegUi = CrashEngine.Runtime.Screen.Oleg.Oleg;

namespace CrashLauncher;

public sealed partial class GameScene
{
    private const int UiFirstGameOverPicture = 4, UiLastGameOverPicture = 8, UiDefaultGameOverPicture = 5;
    private const int PictureKind = 2, PictureIndexShift = 9;

    private static readonly string?[] UiMenuPictures =
        typeof(OlegUi).GetField("Pictures_2E6D30", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as string?[] ?? Array.Empty<string?>();

    private int _menuGameOverPicture = UiDefaultGameOverPicture;

    private static int UiMenuShownPicture(OlegUi oleg) => (int)((oleg.Picture_318 >> 33) & 0xFF);

    private static string? UiMenuPicturePath(OlegUi oleg, int picture)
    {
        if (picture < 0 || picture >= UiMenuPictures.Length || UiMenuPictures[picture] is not { } name) return null;
        return picture == 0 ? $@"Language\{name}\{oleg.LanguageName_309758}.psm" : $@"Language\{name}.psm";
    }

    private static void LoadUiMenuPicture(OlegUi oleg, int picture)
    {
        uint high = (uint)(oleg.Picture_318 >> 32);
        high = (high & 0xFFFE01FFu) | ((uint)picture << PictureIndexShift);
        oleg.Picture_318 = (oleg.Picture_318 & 0xFFFFFFFFul) | ((ulong)high << 32);
        oleg.LoadPicture_170ED0(PictureKind, false);
    }

    private void PrepareUiMenuGroup(OlegUi oleg, int group)
    {
        if (group != OlegUi.GameOverGroup) return;
        LoadUiMenuPicture(oleg, _menuGameOverPicture);
        oleg.Show_259B20(oleg.Groups_08[OlegUi.FlashGroup], 0, 0);
    }

    private void DrawUiMenuGameOverPicker(OlegUi oleg)
    {
        if (_menuScreens.FirstOrDefault(s => s.Key == _menuShownKey) is not { Group: OlegUi.GameOverGroup } shown) return;
        string Label(int picture) => UiMenuPictures[picture]?.Replace(@"GameOver\", "") ?? picture.ToString();
        ImGui.SetNextItemWidth(-1f);
        if (!ImGui.BeginCombo("##uimenugameover", "Game over picture  " + Label(_menuGameOverPicture))) return;
        for (int picture = UiFirstGameOverPicture; picture <= UiLastGameOverPicture && picture < UiMenuPictures.Length; picture++)
        {
            if (!ImGui.Selectable(Label(picture), picture == _menuGameOverPicture)) continue;
            _menuGameOverPicture = picture;
            LoadUiMenuPicture(oleg, picture);
            SettleUiMenu(oleg);
        }
        ImGui.EndCombo();
    }
}
