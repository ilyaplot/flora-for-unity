using System.Runtime.InteropServices;
using UnityEngine;

namespace Flora
{
    /// <summary>One tuft on the ground, laid out exactly as the bush shaders read it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public readonly struct BushInstance
    {
        public const int Stride = sizeof(float) * 8;

        public BushInstance(Vector3 position, float yaw, float scale, float heightScale, float tint, int variant)
        {
            Position = position;
            Yaw = yaw;
            Scale = scale;
            HeightScale = heightScale;
            Tint = tint;
            Variant = (uint)variant;
        }

        /// <summary>Where the tuft grows out of the ground.</summary>
        public Vector3 Position { get; }

        /// <summary>Turn around the vertical, radians.</summary>
        public float Yaw { get; }

        /// <summary>Overall size against the shape.</summary>
        public float Scale { get; }

        /// <summary>Extra height on top of <see cref="Scale"/>: above 1 taller and narrower looking, below 1 squatter.</summary>
        public float HeightScale { get; }

        /// <summary>0..1, picks this tuft's shade of green and its sway phase.</summary>
        public float Tint { get; }

        /// <summary>Which of the kind's prebuilt tufts this one is.</summary>
        public uint Variant { get; }
    }
}
