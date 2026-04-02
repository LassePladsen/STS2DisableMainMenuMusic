using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

namespace DisableMainMenuMusic.DisableMainMenuMusicCode;

internal static class ModConfigBridge
{
    internal const string MainMenuMusicKey = "mainMenuMusicEnabled";
    internal const bool DefaultMainMenuMusicEnabled = false;

    private static bool _available;
    private static bool _registered;
    private static Type? _apiType;
    private static Type? _entryType;
    private static Type? _configTypeEnum;

    // ModConfig is optional. If it is installed we register a toggle so players
    // can re-enable main menu music; otherwise the default disabled behavior stays on.
    internal static void DeferredRegister()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;

        tree.ProcessFrame += OnNextFrame;
    }

    private static void OnNextFrame()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
            return;

        tree.ProcessFrame -= OnNextFrame;

        Detect();
        if (_available)
            Register();
    }

    internal static T GetValue<T>(string key, T fallback)
    {
        if (!_available || _apiType == null)
            return fallback;

        try
        {
            object? result = _apiType
                .GetMethod("GetValue", BindingFlags.Public | BindingFlags.Static)
                ?.MakeGenericMethod(typeof(T))
                .Invoke(null, new object[] { MainFile.ModId, key });

            return result is T typed ? typed : fallback;
        }
        catch
        {
            return fallback;
        }
    }

    private static void Detect()
    {
        try
        {
            Type[] allTypes = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(assembly =>
                {
                    try
                    {
                        return assembly.GetTypes();
                    }
                    catch
                    {
                        return Type.EmptyTypes;
                    }
                })
                .ToArray();

            _apiType = allTypes.FirstOrDefault(type => type.FullName == "ModConfig.ModConfigApi");
            _entryType = allTypes.FirstOrDefault(type => type.FullName == "ModConfig.ConfigEntry");
            _configTypeEnum = allTypes.FirstOrDefault(type => type.FullName == "ModConfig.ConfigType");
            _available = _apiType != null && _entryType != null && _configTypeEnum != null;
        }
        catch
        {
            _available = false;
        }
    }

    private static void Register()
    {
        if (_registered || _apiType == null)
            return;

        _registered = true;

        try
        {
            Array entries = BuildEntries();
            MethodInfo registerMethod = _apiType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(method => method.Name == "Register")
                .OrderByDescending(method => method.GetParameters().Length)
                .First();

            if (registerMethod.GetParameters().Length == 4)
            {
                registerMethod.Invoke(null, new object[]
                {
                    MainFile.ModId,
                    "Disable Main Menu Music",
                    new Dictionary<string, string> { ["en"] = "Disable Main Menu Music" },
                    entries,
                });
            }
            else
            {
                registerMethod.Invoke(null, new object[]
                {
                    MainFile.ModId,
                    "Disable Main Menu Music",
                    entries,
                });
            }

            MainMenuMusicPatches.SetEnabled(GetValue(MainMenuMusicKey, DefaultMainMenuMusicEnabled));
        }
        catch (Exception exception)
        {
            GD.PrintErr($"[{MainFile.ModId}] ModConfig registration failed: {exception}");
        }
    }

    private static Array BuildEntries()
    {
        List<object> entries = new();

        entries.Add(CreateEntry(entry =>
        {
            Set(entry, "Key", MainMenuMusicKey);
            Set(entry, "Label", "Main Menu Music");
            Set(entry, "Type", ParseConfigType("Toggle"));
            Set(entry, "DefaultValue", DefaultMainMenuMusicEnabled);
            Set(entry, "Description", "Play music on the main menu");
            Set(entry, "OnChanged", new Action<object>(value =>
            {
                MainMenuMusicPatches.SetEnabled(Convert.ToBoolean(value));
            }));
        }));

        Array result = Array.CreateInstance(_entryType!, entries.Count);
        for (int i = 0; i < entries.Count; i++)
            result.SetValue(entries[i], i);

        return result;
    }

    private static object CreateEntry(Action<object> configure)
    {
        object instance = Activator.CreateInstance(_entryType!)!;
        configure(instance);
        return instance;
    }

    private static object ParseConfigType(string value)
    {
        return Enum.Parse(_configTypeEnum!, value);
    }

    private static void Set(object target, string propertyName, object value)
    {
        target.GetType().GetProperty(propertyName)?.SetValue(target, value);
    }
}
