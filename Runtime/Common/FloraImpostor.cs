using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// The far pictures of a kind of plant: every variant baked from several sides into one atlas of colour and one of
    /// facing, and a card per variant to show them on with the Flora/Impostor shader. Made by
    /// <see cref="FloraImpostorBaker"/>; owns its textures and mesh.
    /// </summary>
    internal sealed class FloraImpostor : IDisposable
    {
        private static readonly int AlbedoId = Shader.PropertyToID("_ImpostorAlbedo");
        private static readonly int NormalId = Shader.PropertyToID("_ImpostorNormal");
        private static readonly int LayoutId = Shader.PropertyToID("_ImpostorLayout");

        public FloraImpostor(RenderTexture albedo, RenderTexture normal, Mesh cards, int frames, int rows)
        {
            Albedo = albedo ? albedo : throw new ArgumentNullException(nameof(albedo));
            Normal = normal ? normal : throw new ArgumentNullException(nameof(normal));
            Cards = cards ? cards : throw new ArgumentNullException(nameof(cards));
            Frames = frames;
            Rows = rows;
        }

        public RenderTexture Albedo { get; }
        public RenderTexture Normal { get; }

        /// <summary>Submesh <c>variant * levels + level</c>; only the last level of each variant has a card, so the
        /// cards are one more part of the plant for <see cref="FloraGpuRenderer"/>.</summary>
        public Mesh Cards { get; }

        /// <summary>Pictures around the plant.</summary>
        public int Frames { get; }

        /// <summary>Variants, one row of pictures each.</summary>
        public int Rows { get; }

        /// <summary>Hands the pictures to a Flora/Impostor material.</summary>
        public void ApplyTo(Material material)
        {
            if (material == null) throw new ArgumentNullException(nameof(material));
            material.SetTexture(AlbedoId, Albedo);
            material.SetTexture(NormalId, Normal);
            material.SetVector(LayoutId, new Vector4(Frames, Rows, 0f, 0f));
        }

        public void Dispose()
        {
            Albedo.Release();
            Normal.Release();
            UnityEngine.Object.DestroyImmediate(Albedo);
            UnityEngine.Object.DestroyImmediate(Normal);
            UnityEngine.Object.DestroyImmediate(Cards);
        }
    }
}
