using System;
using System.Reflection;
using BrilliantSkies.Ftd.Avatar.Build;
using BrilliantSkies.Ftd.Cameras;
using BrilliantSkies.PlayerProfiles;

namespace HullShaper.Mod.Testing;

/// <summary>Private parts of the game that scenarios need, where the game only changes them for the player's own input.</summary>
internal static class GamePrivates
{
    /// <summary>
    /// Show the mouse cursor as the player's key press does. The game hides the cursor when build mode starts or stops
    /// after the last key press, and it records which it was in a private field that only the key press sets.
    /// </summary>
    public static void ShowCursorInBuildMode()
    {
        Field(typeof(StaticOptionsManager), "isBuildMode", BindingFlags.Static).SetValue(null, cBuild.GetSingleton() is { } build && !build.IsInactive());
        StaticOptionsManager.SetMouseCursorActive(true, MouseCursorModeChangeSource.Manual);
    }

    /// <summary>Move the build camera to a distance from the build marker, as the mouse wheel does.</summary>
    public static void SetZoom(BuildCameraMode camera, float distance) =>
        ((HybridZoom)Field(typeof(BuildCameraMode), "_zoom", BindingFlags.Instance).GetValue(camera)).SetZoom(distance);

    private static FieldInfo Field(Type type, string name, BindingFlags kind) =>
        type.GetField(name, BindingFlags.NonPublic | kind) ?? throw new MissingFieldException(type.Name, name);
}
