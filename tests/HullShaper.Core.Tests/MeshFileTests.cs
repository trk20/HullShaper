using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class MeshFileTests
{
    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void A_body_comes_back_from_its_file_with_the_same_faces_and_folds(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);

        BodyMesh reloaded = Applied(MeshFile.Read(MeshFile.Write(mesh)));

        Surface(reloaded).ShouldBe(Surface(mesh));
        reloaded.Faces.Keys.ShouldBe(mesh.Faces.Keys);
        reloaded.Symmetry.ShouldBe(mesh.Symmetry);
        reloaded.Volume().ShouldBe(mesh.Volume(), 1e-9);
    }

    [Test]
    [Arguments("""{"verts":null,"faces":null}""")]
    [Arguments("""{"verts":{"1":null}}""")]
    [Arguments("""{"verts":{"1":[0,0]}}""")]
    [Arguments("""{"faces":{"1":null}}""")]
    [Arguments("""{"faces":{"1":{"v":null}}}""")]
    [Arguments("""{"faces":{"1":{"v":["7"]}}}""")]
    [Arguments("""{"symmetry":[{"axis":"w","offset":0}]}""")]
    [Arguments("""{"symmetry":[null]}""")]
    [Arguments("[1,2]")]
    [Arguments("{")]
    [Arguments("")]
    public void A_damaged_file_is_refused(string json) => MeshFile.Read(json).Refusal.ShouldNotBeNull();

    [Test]
    [Arguments("""{"version":2}""")]
    [Arguments("""{"version":2,"verts":[[0,0,0]],"faces":"packed"}""")]
    public void A_file_that_a_newer_version_saved_is_refused_as_that_even_if_its_format_changed(string json) =>
        MeshFile.Read(json).Refusal.ShouldBe(MeshFile.SavedByNewerVersion);

    [Test]
    public void A_file_with_a_face_without_corners_is_refused_even_beside_whole_bodies()
    {
        string json = MeshFile.Write(Box().WithCube(new Vec3(0, 0, 20), 3).Mesh);
        string damaged = json.Replace("\"faces\": {", "\"faces\": {\"999\": {\"v\": []},");
        damaged.ShouldNotBe(json);

        MeshFile.Read(damaged).Refusal.ShouldNotBeNull();
    }
}
