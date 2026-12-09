using System;
using UnityEngine;

namespace Flora
{
    /// <summary>
    /// How a kind of tree moves in the scene's <see cref="FloraWind"/> and its pushes. Bark and leaves must bend alike,
    /// or leaves would leave their twigs, so these numbers live on the trees and are handed to both materials.
    /// </summary>
    [Serializable]
    public sealed class TreeMotion
    {
        private const float DefaultTrunkLean = 0.06f;
        private const float DefaultTrunkSway = 0.03f;
        private const float DefaultTrunkSwaySpeed = 0.6f;
        private const float DefaultLimbLength = 5f;
        private const float DefaultLimbLean = 0.12f;
        private const float DefaultLimbSway = 0.07f;
        private const float DefaultLimbSwaySpeed = 1.3f;
        private const float DefaultTwigLength = 1.5f;
        private const float DefaultTwigSway = 0.04f;
        private const float DefaultTwigSwaySpeed = 2.6f;
        private const float DefaultFlutterAmount = 0.025f;
        private const float DefaultFlutterSpeed = 9f;
        private const float DefaultPushResponse = 0.8f;
        private const float DefaultPushTrunk = 0.05f;
        private const float DefaultPushHeight = 4f;
        private const float DefaultPushHighShare = 0.35f;
        private const float MinLength = 0.01f;

        private static readonly int TrunkLeanId = Shader.PropertyToID("_TrunkLean");
        private static readonly int TrunkSwayId = Shader.PropertyToID("_TrunkSway");
        private static readonly int TrunkSwaySpeedId = Shader.PropertyToID("_TrunkSwaySpeed");
        private static readonly int LimbLengthId = Shader.PropertyToID("_LimbLength");
        private static readonly int LimbLeanId = Shader.PropertyToID("_LimbLean");
        private static readonly int LimbSwayId = Shader.PropertyToID("_LimbSway");
        private static readonly int LimbSwaySpeedId = Shader.PropertyToID("_LimbSwaySpeed");
        private static readonly int TwigLengthId = Shader.PropertyToID("_TwigLength");
        private static readonly int TwigSwayId = Shader.PropertyToID("_TwigSway");
        private static readonly int TwigSwaySpeedId = Shader.PropertyToID("_TwigSwaySpeed");
        private static readonly int FlutterAmountId = Shader.PropertyToID("_FlutterAmount");
        private static readonly int FlutterSpeedId = Shader.PropertyToID("_FlutterSpeed");
        private static readonly int PushResponseId = Shader.PropertyToID("_PushResponse");
        private static readonly int PushTrunkId = Shader.PropertyToID("_PushTrunk");
        private static readonly int PushHeightId = Shader.PropertyToID("_PushHeight");
        private static readonly int PushHighShareId = Shader.PropertyToID("_PushHighShare");

        [Header("Stem")]
        [Tooltip("How far the top of the stem leans in a full gust, metres at tree scale 1.")]
        [Min(0f)] public float trunkLean = DefaultTrunkLean;
        [Tooltip("How far the stem top swings back and forth, metres.")]
        [Min(0f)] public float trunkSway = DefaultTrunkSway;
        [Tooltip("Stem swing speed, radians per second.")]
        [Min(0f)] public float trunkSwaySpeed = DefaultTrunkSwaySpeed;

        [Header("Limbs")]
        [Tooltip("Along a limb this far from the stem it swings fully, metres.")]
        [Min(MinLength)] public float limbLength = DefaultLimbLength;
        [Min(0f)] public float limbLean = DefaultLimbLean;
        [Min(0f)] public float limbSway = DefaultLimbSway;
        [Min(0f)] public float limbSwaySpeed = DefaultLimbSwaySpeed;

        [Header("Twigs And Leaves")]
        [Tooltip("Along a twig this far from its limb it flicks fully, metres.")]
        [Min(MinLength)] public float twigLength = DefaultTwigLength;
        [Min(0f)] public float twigSway = DefaultTwigSway;
        [Min(0f)] public float twigSwaySpeed = DefaultTwigSwaySpeed;
        [Tooltip("How far a leaf trembles across its face, metres.")]
        [Min(0f)] public float flutterAmount = DefaultFlutterAmount;
        [Min(0f)] public float flutterSpeed = DefaultFlutterSpeed;

        [Header("Pushes")]
        [Tooltip("How strongly limbs, twigs and leaves follow a push.")]
        [Range(0f, 2f)] public float pushResponse = DefaultPushResponse;
        [Tooltip("Share of a push the stem follows: a stem hardly gives.")]
        [Range(0f, 1f)] public float pushTrunk = DefaultPushTrunk;
        [Tooltip("A push is felt fully up to this height above the ground, metres, and less above it.")]
        [Min(0f)] public float pushHeight = DefaultPushHeight;
        [Tooltip("Share of a push still felt high in the crown.")]
        [Range(0f, 1f)] public float pushHighShare = DefaultPushHighShare;

        /// <summary>Hands the numbers to a tree material.</summary>
        public void ApplyTo(Material material)
        {
            if (material == null) throw new ArgumentNullException(nameof(material));
            material.SetFloat(TrunkLeanId, trunkLean);
            material.SetFloat(TrunkSwayId, trunkSway);
            material.SetFloat(TrunkSwaySpeedId, trunkSwaySpeed);
            material.SetFloat(LimbLengthId, Mathf.Max(limbLength, MinLength));
            material.SetFloat(LimbLeanId, limbLean);
            material.SetFloat(LimbSwayId, limbSway);
            material.SetFloat(LimbSwaySpeedId, limbSwaySpeed);
            material.SetFloat(TwigLengthId, Mathf.Max(twigLength, MinLength));
            material.SetFloat(TwigSwayId, twigSway);
            material.SetFloat(TwigSwaySpeedId, twigSwaySpeed);
            material.SetFloat(FlutterAmountId, flutterAmount);
            material.SetFloat(FlutterSpeedId, flutterSpeed);
            material.SetFloat(PushResponseId, pushResponse);
            material.SetFloat(PushTrunkId, pushTrunk);
            material.SetFloat(PushHeightId, pushHeight);
            material.SetFloat(PushHighShareId, pushHighShare);
        }
    }
}
