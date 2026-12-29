using System.Collections.Generic;
using System.Linq;
using BrilliantSkies.Ftd.Avatar.Build;
using HullShaper.Core;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Where the player is building: the vehicle, the build mirror's planes on it, and the block position of the build marker.</summary>
internal readonly record struct BuildFocus(MainConstruct Construct, bool CursorShown, Symmetry Mirror, Vec3 Marker)
{
    public static BuildFocus? Current()
    {
        if (cBuild.GetSingleton() is not { } build || !build.IsActive() || build.GetCC() is not { Destroyed: false } construct) return null; // outside build mode
        return new BuildFocus(construct, StaticOptionsManager.ShowMouseCursor, MirrorOf(build.buildMarker.mirror.InfoFor(construct)), MarkerOn(construct, build));
    }

    private static Vec3 MarkerOn(MainConstruct construct, cBuild build)
    {
        // The game gives the marker's position on the subobject being built on, such as a turret.
        Vector3 world = build.GetC().SafeLocalToGlobal(build.GetBuildMarkerLocalPosition());
        Vector3 local = UnityView.ConstructToWorldOf(construct).inverse.MultiplyPoint3x4(world);
        return new Vec3(Mathf.Round(local.x), Mathf.Round(local.y), Mathf.Round(local.z));
    }

    private static Symmetry MirrorOf(MirrorSet mirror)
    {
        var planes = new List<MirrorPlane>();
        foreach (MirrorInfo info in new[] { mirror.Primary, mirror.Secondary })
        {
            if (!info.On) continue;
            MirrorPlane? plane = info.plane switch
            {
                BrilliantSkies.Ftd.Avatar.Build.Marker.MirrorPlane.forwardup => new MirrorPlane(Axis.X, info.pos.x),
                BrilliantSkies.Ftd.Avatar.Build.Marker.MirrorPlane.rightup => new MirrorPlane(Axis.Z, info.pos.z),
                BrilliantSkies.Ftd.Avatar.Build.Marker.MirrorPlane.forwardright => new MirrorPlane(Axis.Y, info.pos.y),
                _ => null,
            };
            if (plane is { } p && planes.All(q => q.Axis != p.Axis)) planes.Add(p);
        }
        return Symmetry.Of([.. planes]);
    }
}
