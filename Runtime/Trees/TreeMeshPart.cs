using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// One tree mesh being filled: vertices with the wind data every tree shader reads, and triangles in submeshes,
    /// one per variant and detail level.
    /// </summary>
    internal sealed class TreeMeshPart
    {
        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector4> tangents = new List<Vector4>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Vector2> limbs = new List<Vector2>();
        private readonly List<Vector2> twigs = new List<Vector2>();
        private readonly List<Vector2> leafData = new List<Vector2>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> indices = new List<int>();
        private readonly List<SubMeshDescriptor> submeshes = new List<SubMeshDescriptor>();
        private int submeshStart;

        public int VertexCount => positions.Count;

        public void BeginSubmesh() => submeshStart = indices.Count;

        public void EndSubmesh() =>
            submeshes.Add(new SubMeshDescriptor(submeshStart, indices.Count - submeshStart));

        /// <param name="onGround">1 for litter lying on the ground: the shader lays it on the terrain and keeps it still.</param>
        public void Add(Vector3 position, Vector3 normal, Vector4 tangent, Vector2 uv, Vector4 wind, Vector2 leaf, float openness,
            float onGround = 0f)
        {
            positions.Add(position);
            normals.Add(normal);
            tangents.Add(tangent);
            uvs.Add(uv);
            limbs.Add(new Vector2(wind.x, wind.y));
            twigs.Add(new Vector2(wind.z, wind.w));
            leafData.Add(leaf);
            colors.Add(new Color(openness, onGround, 0f, 1f));
        }

        public void Quad(int first, int second, int third, int fourth)
        {
            indices.Add(first);
            indices.Add(second);
            indices.Add(third);
            indices.Add(first);
            indices.Add(third);
            indices.Add(fourth);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, limbs);
            mesh.SetUVs(2, twigs);
            mesh.SetUVs(3, leafData);
            mesh.SetColors(colors);
            mesh.SetIndexBufferParams(indices.Count, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Count);
            mesh.subMeshCount = submeshes.Count;
            for (var submesh = 0; submesh < submeshes.Count; submesh++) mesh.SetSubMesh(submesh, submeshes[submesh]);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
