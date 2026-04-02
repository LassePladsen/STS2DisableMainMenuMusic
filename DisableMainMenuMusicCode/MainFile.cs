using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace DisableMainMenuMusic.DisableMainMenuMusicCode;

//You're recommended but not required to keep all your code in this package and all your assets in the DisableMainMenuMusic folder.
[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string
        ModId = "DisableMainMenuMusic"; //At the moment, this is used only for the logger and Harmony names.

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } =
        new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        Harmony harmony = new(ModId);

        MainMenuMusicPatches.Apply(harmony);
        ModConfigBridge.DeferredRegister();
    }
}
