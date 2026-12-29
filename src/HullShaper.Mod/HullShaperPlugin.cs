using System;
using System.IO;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Modding;
using UnityEngine;

namespace HullShaper.Mod;

public sealed class HullShaperPlugin : GamePlugin
{
    public string name => "HullShaper";
    public Version version => typeof(HullShaperPlugin).Assembly.GetName().Version;

    public void OnLoad()
    {
        var host = new GameObject("HullShaper") { hideFlags = HideFlags.HideAndDontSave };
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<HullShaperBehaviour>();
        AdvLogger.LogInfo("[HullShaper] loaded");
        // Display as active
        ModProblems.AddModProblem($"{name} v{version.ToString(3)} active!", Path.GetDirectoryName(typeof(HullShaperPlugin).Assembly.Location), description: "", isError: false);
    }

    public void OnSave() { }
}
