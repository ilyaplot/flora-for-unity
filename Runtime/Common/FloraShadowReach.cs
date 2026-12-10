using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Flora
{
    /// <summary>How far from the camera a plant can stand and still throw its shadow into the picture.</summary>
    internal static class FloraShadowReach
    {
        /// <param name="shadowDistance">Shadows are drawn this far from the camera, metres.</param>
        /// <param name="lightDirection">The way the light travels.</param>
        public static float Around(float shadowDistance, float plantHeight, Vector3 lightDirection)
        {
            var fall = -lightDirection.y;
            var along = Mathf.Sqrt(lightDirection.x * lightDirection.x + lightDirection.z * lightDirection.z);
            // A low sun makes the shadow as long as you like; past the shadow distance nobody could tell.
            var length = fall > 0f ? Mathf.Min(plantHeight * along / fall, shadowDistance) : shadowDistance;
            return shadowDistance + length;
        }

        /// <summary>The same for the scene's sun and the shadow distance of the render pipeline in use.</summary>
        public static float InScene(float plantHeight)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var shadowDistance = pipeline != null ? pipeline.shadowDistance : QualitySettings.shadowDistance;
            var sun = RenderSettings.sun;
            return sun != null ? Around(shadowDistance, plantHeight, sun.transform.forward) : shadowDistance;
        }
    }
}
