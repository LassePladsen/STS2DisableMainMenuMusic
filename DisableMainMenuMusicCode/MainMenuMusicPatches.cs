using System;
using System.Collections.Generic;
using System.Reflection;
using Godot;
using HarmonyLib;

namespace DisableMainMenuMusic.DisableMainMenuMusicCode;

internal static class MainMenuMusicPatches
{
    private const string AudioManagerTypeName = "MegaCrit.Sts2.Core.Nodes.Audio.NAudioManager";
    private const string GameTypeName = "MegaCrit.Sts2.Core.Nodes.NGame";
    private const string MainMenuTypeName = "MegaCrit.Sts2.Core.Nodes.Screens.MainMenu.NMainMenu";

    internal static bool IsEnabled { get; private set; } = ModConfigBridge.DefaultMainMenuMusicEnabled;

    internal static void Apply(Harmony harmony)
    {
        Type? audioManagerType = AccessTools.TypeByName(AudioManagerTypeName);
        if (audioManagerType == null)
        {
            GD.PrintErr($"[{MainFile.ModId}] Could not find {AudioManagerTypeName}.");
            return;
        }

        PatchNamedMethods(harmony, audioManagerType, "UpdateMusic");
        PatchNamedMethods(harmony, audioManagerType, "PlayMusic");
    }

    internal static void SetEnabled(bool enabled)
    {
        IsEnabled = enabled;

        if (!IsMainMenuActive())
            return;

        if (enabled)
            TryRefreshMainMenuMusic();
        else
            TryStopMusic();
    }

    private static void PatchNamedMethods(Harmony harmony, Type targetType, string methodName)
    {
        MethodInfo prefix = AccessTools.DeclaredMethod(typeof(MainMenuMusicPatches), nameof(BlockMenuMusicPrefix))!;

        foreach (MethodInfo method in targetType.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
        {
            if (method.Name != methodName)
                continue;

            harmony.Patch(method, prefix: new HarmonyMethod(prefix));
        }
    }

    private static bool BlockMenuMusicPrefix(object __instance)
    {
        if (!ShouldSuppressMainMenuMusic())
            return true;

        TryInvokeNoArgMethod(__instance, "StopMusic");
        return false;
    }

    private static bool ShouldSuppressMainMenuMusic()
    {
        return !IsEnabled && IsMainMenuActive();
    }

    private static bool IsMainMenuActive()
    {
        Node? gameNode = FindNodeByTypeName(GameTypeName);
        if (gameNode != null && TryReadMainMenuState(gameNode, out bool isMainMenu))
            return isMainMenu;

        Node? mainMenuNode = FindNodeByTypeName(MainMenuTypeName);
        if (mainMenuNode is CanvasItem canvasItem)
            return canvasItem.IsVisibleInTree();

        return mainMenuNode != null && mainMenuNode.IsInsideTree();
    }

    private static bool TryReadMainMenuState(object gameNode, out bool isMainMenu)
    {
        foreach (string memberName in new[] { "isMainMenu", "IsMainMenu" })
        {
            PropertyInfo? property = AccessTools.Property(gameNode.GetType(), memberName);
            if (property?.PropertyType == typeof(bool))
            {
                object? value = property.GetValue(gameNode);
                if (value is bool propertyValue)
                {
                    isMainMenu = propertyValue;
                    return true;
                }
            }

            FieldInfo? field = AccessTools.Field(gameNode.GetType(), memberName);
            if (field?.FieldType == typeof(bool))
            {
                object? value = field.GetValue(gameNode);
                if (value is bool fieldValue)
                {
                    isMainMenu = fieldValue;
                    return true;
                }
            }
        }

        isMainMenu = false;
        return false;
    }

    private static void TryRefreshMainMenuMusic()
    {
        Node? audioManager = FindNodeByTypeName(AudioManagerTypeName);
        if (audioManager == null)
            return;

        if (!TryInvokeNoArgMethod(audioManager, "UpdateMusic"))
            TryInvokeNoArgMethod(audioManager, "PlayMusic");
    }

    private static void TryStopMusic()
    {
        Node? audioManager = FindNodeByTypeName(AudioManagerTypeName);
        if (audioManager != null)
            TryInvokeNoArgMethod(audioManager, "StopMusic");
    }

    private static bool TryInvokeNoArgMethod(object target, string methodName)
    {
        foreach (MethodInfo method in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (method.Name != methodName || method.GetParameters().Length != 0)
                continue;

            try
            {
                method.Invoke(target, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        return false;
    }

    private static Node? FindNodeByTypeName(string typeName)
    {
        if (Engine.GetMainLoop() is not SceneTree tree || tree.Root == null)
            return null;

        return FindNodeByTypeName(tree.Root, typeName);
    }

    private static Node? FindNodeByTypeName(Node root, string typeName)
    {
        if (root.GetType().FullName == typeName)
            return root;

        for (int i = 0; i < root.GetChildCount(); i++)
        {
            Node child = root.GetChild(i);
            Node? match = FindNodeByTypeName(child, typeName);
            if (match != null)
                return match;
        }

        return null;
    }
}
