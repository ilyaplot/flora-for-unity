using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Flora.Tests
{
    /// <summary>
    /// Every plant type lights itself, fades its detail and casts shadows through the shared module in
    /// Runtime/Common/Shaders, so a plant shader that does it on its own is a copy and fails here.
    /// </summary>
    public sealed class SharedShadingTests
    {
        private const string PackageRoot = "Packages/com.ilyaplot.flora/Runtime";
        private const string SharedFolder = "Common";

        // Calls that belong to the shared lighting and shadow code only.
        private static readonly string[] SharedOnlyCalls =
        {
            "GetMainLight(", "SampleSH(", "ApplyShadowBias(", "GetScreenSpaceAmbientOcclusion(",
        };

        // The grass shader is older than the shared module and moves onto it next; nothing else may join this list.
        private static readonly string[] NotYetShared = { "Grass/Shaders/Grass.shader" };

        [Test]
        public void OnlyTheSharedModuleLightsPlants()
        {
            var copies = new List<string>();
            foreach (var path in ShaderFiles())
            {
                var relative = path.Substring(Path.GetFullPath(PackageRoot).Length + 1).Replace('\\', '/');
                if (relative.StartsWith(SharedFolder + "/") || NotYetShared.Contains(relative)) continue;
                var text = File.ReadAllText(path);
                copies.AddRange(SharedOnlyCalls.Where(text.Contains).Select(call => relative + ": " + call));
            }

            Assert.That(copies, Is.Empty, "Light, shadows and occlusion come from Runtime/Common/Shaders, not from a copy.");
        }

        private static IEnumerable<string> ShaderFiles() =>
            Directory.EnumerateFiles(Path.GetFullPath(PackageRoot), "*.*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".hlsl") || path.EndsWith(".shader"));
    }
}
