using Shouldly;
using static HullShaper.Core.Tests.Meshes;

namespace HullShaper.Core.Tests;

public class FoldingTests
{
    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void Mirror_partners_fold_along_mirrored_lines_before_and_after_a_flip(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);
        FoldsShouldBeMirrored(mesh);

        int[] bent = [.. Folds(mesh).Select(f => f.Face)];
        if (bent.Length > 0) FoldsShouldBeMirrored(Applied(mesh.FlipFolds(bent)));
    }

    [Test]
    public void Flipping_a_fold_twice_puts_it_back()
    {
        BodyMesh box = Box();
        BodyMesh bent = Applied(box.Move([VertexAt(box, new Vec3(2, 0, 5))], Port));
        int side = Folds(bent)[0].Face;

        BodyMesh flipped = Applied(bent.FlipFolds([side]));

        Folds(flipped).ShouldNotBe(Folds(bent));
        Folds(Applied(flipped.FlipFolds([side]))).ShouldBe(Folds(bent));
    }

    [Test]
    public void A_flat_face_has_no_fold_to_flip()
    {
        BodyMesh box = Box();
        box.FlipFolds([Facing(box, Up)]).Refusal.ShouldBe(Refusal.NoBentFace);
    }

    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void Making_a_fold_line_an_edge_keeps_the_shape(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);
        foreach (Chord fold in Folds(mesh))
        {
            BodyMesh split = Applied(mesh.MakeEdges([fold]));

            split.Volume().ShouldBe(mesh.Volume(), 1e-9);
            split.Faces.Values.SelectMany(f => Loops.Edges(f.Loop)).ShouldContain(fold.Ends);
            ShouldBeSound(split);
        }
    }

    [Test]
    [MethodDataSource(typeof(SampleBodies), nameof(SampleBodies.Names))]
    public void Drawing_on_the_edge_of_a_bent_face_keeps_its_folds(string name)
    {
        BodyMesh mesh = SampleBodies.Named(name);
        foreach (BodyMesh folded in Folds(mesh).Select(f => mesh.FlipFolds([f.Face]).Mesh).OfType<BodyMesh>().Prepend(mesh))
            foreach (int flat in folded.Faces.Keys.Where(f => FacePlane.Of(folded, f).IsFlat))
                foreach (Edge edge in Loops.Edges(folded.Faces[flat].Loop))
                {
                    Vec3 onEdge = PointOn(folded, edge, 0.25), inside = FacePlane.Of(folded, flat).Centroid;
                    Vec3 onNextEdge = PointOn(folded, Loops.Edges(folded.Faces[flat].Loop).First(e => !e.Equals(edge)), 0.5);
                    EditResult[] drawings =
                    [
                        folded.Draw(flat, Shape.Point(onEdge)),
                        folded.Sketch(flat, Shape.Line([onEdge, onNextEdge])),
                        folded.Sketch(flat, Shape.Line([onEdge, inside])).Mesh?.ResolveSketches([onEdge]) ?? Refusal.CantSplitFace,
                    ];
                    foreach (BodyMesh drawn in drawings.Select(d => d.Mesh).OfType<BodyMesh>()) drawn.Volume().ShouldBe(folded.Volume(), 1e-3);
                }
    }

    private static Vec3 PointOn(BodyMesh mesh, Edge edge, double along) => mesh.Vertices[edge.Low] + (mesh.Vertices[edge.High] - mesh.Vertices[edge.Low]) * along;

    private static List<Chord> Folds(BodyMesh mesh) => [.. MeshTriangulation.Of(mesh).Faces.SelectMany(f => f.Value.Folds.Select(e => new Chord(e, f.Key)))];

    private static void FoldsShouldBeMirrored(BodyMesh mesh)
    {
        List<Edge> folds = [.. Folds(mesh).Select(f => f.Ends)];
        folds.Select(e => EdgeBetween(mesh, Mirrored(mesh.Vertices[e.Low]), Mirrored(mesh.Vertices[e.High]))).ShouldBe(folds, ignoreOrder: true);
    }
}
