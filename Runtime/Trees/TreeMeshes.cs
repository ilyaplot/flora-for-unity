using UnityEngine;

namespace Flora
{
    /// <summary>One tree of a shape at full detail as plain meshes, for previews and for baking its far picture.</summary>
    public static class TreeMeshes
    {
        private static readonly TreeDetail Full = new TreeDetail(8, 0f, 1);

        public static (Mesh bark, Mesh leaves) Build(TreeShape shape, uint seed, float barkTileMetres)
        {
            shape.Validate();
            var builder = new TreeMeshBuilder();
            builder.AddTree(new TreeSkeleton(shape, seed), shape, Full, barkTileMetres);
            return (builder.BuildBark("Tree bark"), builder.BuildLeaves("Tree leaves"));
        }
    }
}
