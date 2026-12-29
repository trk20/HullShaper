namespace HullShaper.Core;

/// <summary>Camera seen from construct space. Projects construct-space points onto the screen and back.</summary>
public interface IView
{
    Vec3 CameraPosition { get; }

    double ScreenWidth { get; }
    double ScreenHeight { get; }

    /// <summary>Null behind the camera.</summary>
    ScreenPoint? ToScreen(Vec3 p);

    Ray RayThrough(ScreenPoint s);

    /// <summary>Width of a pixel, in metres, at a point's distance from the camera.</summary>
    double PixelSize(Vec3 p);
}
