using System;
using BrilliantSkies.Core.Logger;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Unity component that updates and draws the body editor on every frame. In Debug builds it also runs the test control channel.</summary>
internal sealed class HullShaperBehaviour : MonoBehaviour
{
    private readonly FrameSpreadWork _blockWork = new();
    private BodyRenderer? _renderer;
    private GameKeys? _gameKeys;
    private BodyEditor? _editor;
#if HULLSHAPER_TEST_CONTROL
    private Testing.TestControl? _testControl;
#endif
    private void Start() => RunLoggingFailure("starting the body editor", () =>
    {
        BodyKeysScreen.AddToOptionsMenu();
        var keys = new EditorKeys();
        _gameKeys = GameKeys.TurnOffWhile(keys.AreInUse, keys.EscapeIsInUse);
        _editor = new BodyEditor(_blockWork, keys, _gameKeys);
        _renderer = new BodyRenderer();
#if HULLSHAPER_TEST_CONTROL
        _testControl = Testing.TestControl.StartIfRequested(_editor, _blockWork);
        if (_testControl is not null) AdvLogger.LogInfo($"[HullShaper] test control listening on port {_testControl.Port}");
#endif
    });

    private void Update()
    {
#if HULLSHAPER_TEST_CONTROL
        RunLoggingFailure("test control", () => _testControl?.Update(StaticConstructablesManager.Constructables));
#endif
        _blockWork.Update();
        // The editor is turned off after its first exception, so that it doesn't fail again on every frame.
        if (_editor is { } editor && !RunLoggingFailure("the body editor", editor.Update)) TurnEditorOff();
    }

    private void LateUpdate()
    {
        if (_renderer is { } renderer && !RunLoggingFailure("drawing the body", () => Draw(renderer))) TurnDrawingOff();
    }

    private void Draw(BodyRenderer renderer)
    {
        if (_editor is not { } editor) return;
        if (editor.ShownBody() is { } body && Camera.main is { } camera) renderer.Draw(body.Mesh, new UnityView(camera, body.Construct), body.WithFaces);
        editor.DrawOverlay();
    }

    private static bool RunLoggingFailure(string what, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            AdvLogger.LogException($"[HullShaper] {what} failed", ex, LogOptions.None);
            return false;
        }
    }

    private void TurnEditorOff()
    {
        _gameKeys?.Dispose();
        _editor?.Dispose();
        _editor = null;
    }

    private void TurnDrawingOff()
    {
        _renderer?.Dispose();
        _renderer = null;
    }

    private void OnDestroy()
    {
#if HULLSHAPER_TEST_CONTROL
        _testControl?.Dispose();
#endif
        TurnEditorOff();
        TurnDrawingOff();
    }
}
