using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flora
{
    /// <summary>
    /// Bakes <see cref="FloraImpostor"/> pictures: the still plant at full detail, seen square-on from evenly spread
    /// sides with an orthographic camera, through each part's own bake pass (LightMode "FloraImpostorBake", packed
    /// with FloraImpostorBake.hlsl).
    /// </summary>
    internal static class FloraImpostorBaker
    {
        private const string BakePassName = "FloraImpostorBake";
        private const int DepthBits = 24;
        private const float FullTurn = 360f;
        private const float CameraBackoff = 2f;
        private const float NearPlane = 0.01f;
        private const float Half = 0.5f;
        private static readonly int[] CardTriangles = { 0, 2, 1, 0, 3, 2 };
        private static readonly Vector2[] CardCorners = { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };

        /// <param name="parts">The plant's meshes, such as bark and leaves; in each, submesh <c>variant * levels</c> is
        /// the variant at full detail.</param>
        /// <param name="materials">One for each part, with a bake pass.</param>
        /// <param name="background">Colour of the empty space around the plant: close to the plant's own, so the
        /// card's cut-out edge has no black or white rim.</param>
        public static FloraImpostor Bake(IReadOnlyList<Mesh> parts, IReadOnlyList<Material> materials, int variants, int levels,
            int frames, int resolution, Color background)
        {
            if (parts == null || parts.Count == 0) throw new ArgumentException("Nothing to bake.", nameof(parts));
            if (materials == null || materials.Count != parts.Count)
                throw new ArgumentException("Every part needs its material.", nameof(materials));
            var passes = new int[parts.Count];
            for (var part = 0; part < parts.Count; part++) passes[part] = PassOf(materials[part]);
            var albedo = Target(frames * resolution, variants * resolution, RenderTextureReadWrite.sRGB);
            var normal = Target(frames * resolution, variants * resolution, RenderTextureReadWrite.Linear);
            var depth = new RenderTexture(frames * resolution, variants * resolution, DepthBits, RenderTextureFormat.Depth);
            depth.Create();

            var frameBoxes = new List<Rect>();
            using (var commands = new CommandBuffer { name = "Flora far pictures" })
            {
                commands.SetRenderTarget(new RenderTargetIdentifier[] { albedo, normal }, depth);
                background.a = 0f;
                commands.ClearRenderTarget(true, false, background);
                // The facing picture's empty space points up, so its rim lights like the crown's top, not black.
                commands.SetRenderTarget(normal);
                commands.ClearRenderTarget(false, true, new Color(Half, 1f, Half, 0f));
                commands.SetRenderTarget(new RenderTargetIdentifier[] { albedo, normal }, depth);
                for (var variant = 0; variant < variants; variant++)
                {
                    var submesh = variant * levels;
                    var box = FrameBox(BoundsOf(parts, submesh));
                    frameBoxes.Add(box);
                    for (var frame = 0; frame < frames; frame++)
                    {
                        commands.SetViewport(new Rect(frame * resolution, variant * resolution, resolution, resolution));
                        SetCamera(commands, box, FullTurn * frame / frames);
                        for (var part = 0; part < parts.Count; part++)
                            commands.DrawMesh(parts[part], Matrix4x4.identity, materials[part], submesh, passes[part]);
                    }
                }

                commands.GenerateMips(albedo);
                commands.GenerateMips(normal);
                Graphics.ExecuteCommandBuffer(commands);
            }

            depth.Release();
            UnityEngine.Object.DestroyImmediate(depth);
            return new FloraImpostor(albedo, normal, Cards(frameBoxes, levels), frames, variants);
        }

        /// <summary>The square a variant is baked in, across the plant (x, centred on its base) and up (y), metres;
        /// wide enough for the plant seen from any side.</summary>
        internal static Rect FrameBox(Bounds bounds)
        {
            var reachX = Mathf.Max(Mathf.Abs(bounds.min.x), Mathf.Abs(bounds.max.x));
            var reachZ = Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z));
            var reach = Mathf.Sqrt(reachX * reachX + reachZ * reachZ);
            var bottom = Mathf.Min(0f, bounds.min.y);
            var size = Mathf.Max(reach * 2f, bounds.max.y - bottom);
            return new Rect(-size * Half, bottom, size, size);
        }

        private static Bounds BoundsOf(IReadOnlyList<Mesh> parts, int submesh)
        {
            var bounds = parts[0].GetSubMesh(submesh).bounds;
            for (var part = 1; part < parts.Count; part++) bounds.Encapsulate(parts[part].GetSubMesh(submesh).bounds);
            return bounds;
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

            var mesh = new Mesh { name = "Flora far pictures", hideFlags = HideFlags.HideAndDontSave };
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
