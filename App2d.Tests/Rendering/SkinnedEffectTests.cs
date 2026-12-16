using App2d.Core.Characters.Attachments;
using App2d.Core.Geometry.Shapes;
using App2d.Core.Kinematics;
using App2d.Core.Mathematics.Transforms;
using App2d.Core.Rendering;

namespace App2d.Tests.Rendering;

public sealed class SkinnedEffectTests
{
    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(1f, -1f)]
    public void MarkingsFollowTheDeformedCornersAndTheirInterpolatedLayers(float time, float displacement)
    {
        var skeleton = new Skeleton2D(new Joint2D("shoulder", Skeleton2D.NoParent, default),
            new Joint2D("elbow", 0, default), new Joint2D("tip", (JointId)1, default))
        {
            Mounts = [Mount2D.On("shoulder", 0), Mount2D.On("elbow", (JointId)1), Mount2D.On("tip", (JointId)2)]
        };
        var outline = SimplePolygon2D.Create([new(0, 0), new(4, 0), new(0, 4)]);
        var wing = Attachment.Skin("wing", outline, [new(0, default), new((MountId)1, default), new((MountId)2, default)],
            new() { Fill = "#ffffff" },
            effects:
            [
                new ClippedMarkingsEffect([new("#ff0000", [new(1, 1), new(2, 1), new(1, 2)])]),
                new WaveEffect2D(new(0, 1), new(MathF.PI / 4, 0), MathF.PI)
            ]);
        RigidTransform2D[] world = [new(new(10, 0)), new(new(14, 0)), new(new(10, 8))];
        var pose = new PosedSkeleton2D(skeleton, world, [2f, 6f, 10f]);
        var mesh = new LayeredMesh(6);

        wing.Paint(mesh, pose, time);

        var vertices = mesh.Vertices.ToArray();
        Assert.Equal(6, vertices.Length);
        void Check(Color4b color, float x, float y, float layer)
        {
            var vertex = Assert.Single(vertices, v => v.Color == color && Vector2f.Distance(v.Position.XY, new(x, y)) < .0001f);
            Assert.Equal(layer, vertex.Layer, 6);
        }
        Check(Color4b.White, 10, displacement, 2);
        Check(Color4b.White, 14, -displacement, 6);
        Check(Color4b.White, 10, 8 + displacement, 10);

        Check(Color4b.Red, 11, 2 + .5f * displacement, 5 - PaintPatch.Lift);
        Check(Color4b.Red, 12, 2, 6 - PaintPatch.Lift);
        Check(Color4b.Red, 11, 4 + .5f * displacement, 7 - PaintPatch.Lift);
    }
}
