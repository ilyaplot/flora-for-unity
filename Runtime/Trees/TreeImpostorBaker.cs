using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// The far pictures of a kind of tree: every variant baked from several sides into one atlas of colour and one of
    /// facing, and a card per variant to show them on. Built once with the trees; owns its textures and mesh.
    /// </summary>
    internal sealed class TreeImpostor : IDisposable
    {
        public TreeImpostor(RenderTexture albedo, RenderTexture normal, Mesh cards, int frames, int rows)
        {
            Albedo = albedo;
            Normal = normal;
            Cards = cards;
            Frames = frames;
            Rows = rows;
        }

        public RenderTexture Albedo { get; }
        public RenderTexture Normal { get; }
        /// <summary>Submesh <c>variant * levels + level</c>; only the last level of each variant has a card.</summary>
        public Mesh Cards { get; }
        public int Frames { get; }
        public int Rows { get; }

        public void Dispose()
        {
            Albedo.Release();
            Normal.Release();
            UnityEngine.Object.DestroyImmediate(Albedo);
            UnityEngine.Object.DestroyImmediate(Normal);
            UnityEngine.Object.DestroyImmediate(Cards);
        }
    }

    /// <summary>
    /// Bakes <see cref="TreeImpostor"/> pictures: the still tree at full detail, seen square-on from evenly spread
    /// sides with an orthographic camera, through the bark and leaf materials' own bake pass.
    /// </summary>
    internal static class TreeImpostorBaker
    {
        private const string BakePassName = "FloraTreeBake";
        private const int DepthBits = 24;
        private const float FullTurn = 360f;
        private const float CameraBackoff = 2f;
        private const float NearPlane = 0.01f;
        private const float Half = 0.5f;
        // Empty space around the tree takes a dark leafy colour, so the card's cut-out edge has no black or white rim.
        private const float ClearShare = 0.45f;
        private static readonly int[] CardTriangles = { 0, 2, 1, 0, 3, 2 };
        private static readonly Vector2[] CardCorners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };

        /// <param name="bark">Tree bark meshes; submesh <c>variant * levels</c> is the variant at full detail.</param>
        public static TreeImpostor Bake(Mesh bark, Mesh leaves, int variants, int levels, Material barkMaterial,
            Material leafMaterial, int frames, int resolution)
        {
            if (bark == null) throw new ArgumentNullException(nameof(bark));
            if (leaves == null) throw new ArgumentNullException(nameof(leaves));
            var barkPass = PassOf(barkMaterial);
            var leafPass = PassOf(leafMaterial);
            var albedo = Target(frames * resolution, variants * resolution, RenderTextureReadWrite.sRGB);
            var normal = Target(frames * resolution, variants * resolution, RenderTextureReadWrite.Linear);
            var depth = new RenderTexture(frames * resolution, variants * resolution, DepthBits, RenderTextureFormat.Depth);
            depth.Create();

            var frameBoxes = new List<Rect>();
            using (var commands = new CommandBuffer { name = "Flora tree far pictures" })
            {
                commands.SetRenderTarget(new RenderTargetIdentifier[] { albedo, normal }, depth);
                var clear = leafMaterial.HasProperty("_BaseColor") ? leafMaterial.GetColor("_BaseColor") * ClearShare : Color.black;
                clear.a = 0f;
                commands.ClearRenderTarget(true, false, clear);
                // The facing picture's empty space points up, so its rim lights like the crown's top, not black.
                commands.SetRenderTarget(normal);
                commands.ClearRenderTarget(false, true, new Color(Half, 1f, Half, 0f));
                commands.SetRenderTarget(new RenderTargetIdentifier[] { albedo, normal }, depth);
                for (var variant = 0; variant < variants; variant++)
                {
                    var submesh = variant * levels;
                    var box = FrameBox(bark.GetSubMesh(submesh).bounds, leaves.GetSubMesh(submesh).bounds);
                    frameBoxes.Add(box);
                    for (var frame = 0; frame < frames; frame++)
                    {
                        commands.SetViewport(new Rect(frame * resolution, variant * resolution, resolution, resolution));
                        SetCamera(commands, box, FullTurn * frame / frames);
                        commands.DrawMesh(bark, Matrix4x4.identity, barkMaterial, submesh, barkPass);
                        commands.DrawMesh(leaves, Matrix4x4.identity, leafMaterial, submesh, leafPass);
                    }
                }

                commands.GenerateMips(albedo);
                commands.GenerateMips(normal);
                Graphics.ExecuteCommandBuffer(commands);
            }

            depth.Release();
            UnityEngine.Object.DestroyImmediate(depth);
            return new TreeImpostor(albedo, normal, Cards(frameBoxes, levels), frames, variants);
        }

        /// <summary>The square a variant is baked in, across the tree (x, centred on the stem) and up (y), metres.</summary>
        internal static Rect FrameBox(Bounds bark, Bounds leaves)
        {
            var bounds = bark;
            bounds.Encapsulate(leaves);
            var reachX = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
            var reachZ = Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z));
            var reach = Mathf.Sqrt(reachX * reachX + reachZ * reachZ);
            var bottom = Mathf.Min(0f, bounds.min.y);
            var size = Mathf.Max(reach * 2f, bounds.max.y - bottom);
            return new Rect(-size * Half, bottom, size, size);
        }

        private static void SetCamera(CommandBuffer commands, Rect box, float azimuth)
        {
            var size = box.width;
            var centre = new Vector3(0f, box.center.y, 0f);
            var side = Quaternion.Euler(0f, azimuth, 0f) * Vector3.forward;
            var position = centre + side * (size * CameraBackoff);
            var rotation = Quaternion.LookRotation(-side, Vector3.up);
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            var half = size * Half;
            var projection = Matrix4x4.Ortho(-half, half, -half, half, NearPlane, size * (CameraBackoff + 1f));
            commands.SetViewProjectionMatrices(view, projection);
        }

        private static Mesh Cards(List<Rect> boxes, int levels)
        {
            var positions = new List<Vector3>();
            var uvs = new List<Vector2>();
            var rows = new List<Vector2>();
            var indices = new List<int>();
            var submeshes = new List<SubMeshDescriptor>();
            for (var variant = 0; variant < boxes.Count; variant++)
            {
                for (var level = 0; level < levels - 1; level++) submeshes.Add(new SubMeshDescriptor(indices.Count, 0));
                var box = boxes[variant];
                var first = positions.Count;
                var row = new Vector2(variant, 0f);
                foreach (var corner in CardCorners)
                {
                    positions.Add(new Vector3(Mathf.Lerp(box.xMin, box.xMax, corner.x), Mathf.Lerp(box.yMin, box.yMax, corner.y), 0f));
                    uvs.Add(corner);
                    rows.Add(row);
                }

                var start = indices.Count;
                foreach (var corner in CardTriangles) indices.Add(first + corner);
                submeshes.Add(new SubMeshDescriptor(start, indices.Count - start));
            }

            var mesh = new Mesh { name = "Tree far pictures", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, rows);
            mesh.SetIndexBufferParams(indices.Count, IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Count);
            mesh.subMeshCount = submeshes.Count;
            for (var submesh = 0; submesh < submeshes.Count; submesh++) mesh.SetSubMesh(submesh, submeshes[submesh]);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static RenderTexture Target(int width, int height, RenderTextureReadWrite readWrite)
        {
            var texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, readWrite)
            {
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            return texture;
        }

        private static int PassOf(Material material)
        {
            if (material == null) throw new ArgumentNullException(nameof(material));
            var pass = material.FindPass(BakePassName);
            if (pass < 0) throw new ArgumentException($"{material.shader.name} has no {BakePassName} pass to bake far pictures with.");
            return pass;
        }
    }
}
