using System;
using HullShaper.Core;
using UnityEngine;
using Ray = HullShaper.Core.Ray;

namespace HullShaper.Mod;

/// <summary>Unity camera seen from a construct's space. Screen positions are Unity's: in pixels, with y running up.</summary>
internal sealed class UnityView : IView
{
    private readonly Camera _camera;
    private readonly Matrix4x4 _worldToConstruct;
    private readonly Vec3 _forward;

    // Worked out once, because the pixel size is needed for every line that is drawn.
    private readonly double _pixelSize, _pixelSizePerMetre;

    public UnityView(Camera camera, MainConstruct construct)
    {
        _camera = camera;
        ConstructToWorld = ConstructToWorldOf(construct);
        _worldToConstruct = ConstructToWorld.inverse;
        CameraPosition = ToVec3(_worldToConstruct.MultiplyPoint3x4(camera.transform.position));
        ScreenWidth = camera.pixelWidth;
        ScreenHeight = camera.pixelHeight;
        _forward = ToVec3(_worldToConstruct.MultiplyVector(camera.transform.forward));
        if (camera.orthographic) _pixelSize = 2 * camera.orthographicSize / ScreenHeight;
        else _pixelSizePerMetre = 2 * Math.Tan(camera.fieldOfView * 0.5 * Mathf.Deg2Rad) / ScreenHeight;
    }

    public Matrix4x4 ConstructToWorld { get; }
    public Vec3 CameraPosition { get; }
    public double ScreenWidth { get; }
    public double ScreenHeight { get; }

    public ScreenPoint? ToScreen(Vec3 p)
    {
        Vector3 s = _camera.WorldToScreenPoint(ConstructToWorld.MultiplyPoint3x4(ToVector3(p)));
        return s.z > 0 ? new ScreenPoint(s.x, s.y) : null;
    }

    public Ray RayThrough(ScreenPoint s)
    {
        UnityEngine.Ray ray = _camera.ScreenPointToRay(ToVector2(s));
        Vec3 direction = ToVec3(_worldToConstruct.MultiplyVector(ray.direction));
        return new Ray(ToVec3(_worldToConstruct.MultiplyPoint3x4(ray.origin)), direction / direction.Length);
    }

    public double PixelSize(Vec3 p) => _pixelSize + _pixelSizePerMetre * Math.Abs((p - CameraPosition).Dot(_forward));

    public static Matrix4x4 ConstructToWorldOf(MainConstruct construct) =>
        Matrix4x4.TRS(construct.myTransform.position, construct.myTransform.rotation, Vector3.one);

    public static Vector3 ToVector3(Vec3 p) => new((float)p.X, (float)p.Y, (float)p.Z);

    public static Vec3 ToVec3(Vector3 v) => new(v.x, v.y, v.z);

    public static Vector2 ToVector2(ScreenPoint p) => new((float)p.X, (float)p.Y);

    public static ScreenPoint ToScreenPoint(Vector2 v) => new(v.x, v.y);
}
