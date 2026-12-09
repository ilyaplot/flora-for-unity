using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Flora.Tests
{
    public sealed class AloneScatterTests
    {
        private const float Tolerance = 1e-4f;
        private static readonly Rect Area = new Rect(-30f, -30f, 60f, 60f);

        private static FloraScatterSettings Alone(int count, float spacing) => new FloraScatterSettings
        {
            alone = true, groupCount = count, spacing = spacing, minScale = 0.4f, maxScale = 1f
        };

        [Test]
        public void PlantsGatherInGroupsUnlessToldToStandAlone()
        {
            Assert.That(new FloraScatterSettings().alone, Is.False);
        }

        [Test]
        public void LonePlantsKeepTheSpacingFromEveryOtherPlant()
        {
            var settings = Alone(30, 6f);
            var plants = FloraScatter.Scatter(Area, settings, 1, 7u, spot => spot.x * 0.1f, _ => 1f);
            Assert.That(plants.Count, Is.InRange(10, settings.groupCount));
            foreach (var plant in plants)
            {
                var spot = new Vector2(plant.Position.x, plant.Position.z);
                Assert.That(Area.Contains(spot));
                Assert.That(plant.Position.y, Is.EqualTo(spot.x * 0.1f).Within(Tolerance), "Plants stand on the ground.");
                Assert.That(plant.Scale, Is.InRange(settings.minScale, settings.maxScale));
                Assert.That(plant.HeightScale, Is.EqualTo(1f));
                Assert.That(plant.Tint, Is.InRange(0f, 1f));
                foreach (var other in plants.Where(other => !other.Equals(plant)))
                    Assert.That(Vector2.Distance(spot, new Vector2(other.Position.x, other.Position.z)),
                        Is.GreaterThanOrEqualTo(settings.spacing));
            }
        }

        [Test]
        public void LonePlantsStopAtTheCount()
        {
            var plants = FloraScatter.Scatter(Area, Alone(7, 0f), 1, 2u, _ => 0f, _ => 1f);
            Assert.That(plants.Count, Is.EqualTo(7));
        }

        [Test]
        public void LonePlantsStayOutWhereChanceIsZero()
        {
            var plants = FloraScatter.Scatter(Area, Alone(20, 3f), 1, 3u, _ => 0f, spot => spot.x < 0f ? 0f : 1f);
            Assert.That(plants, Is.Not.Empty);
            Assert.That(plants.All(plant => plant.Position.x >= 0f));
        }

        [Test]
        public void LonePlantsRepeatForTheSameSeed()
        {
            var settings = Alone(12, 5f);
            var first = FloraScatter.Scatter(Area, settings, 3, 9u, _ => 0f, _ => 1f);
            var second = FloraScatter.Scatter(Area, settings, 3, 9u, _ => 0f, _ => 1f);
            var other = FloraScatter.Scatter(Area, settings, 3, 10u, _ => 0f, _ => 1f);
            Assert.That(second, Is.EqualTo(first));
            Assert.That(other, Is.Not.EqualTo(first));
        }

        [Test]
        public void LonePlantsPickFromThePrebuiltVariants()
        {
            var plants = FloraScatter.Scatter(Area, Alone(20, 3f), 3, 4u, _ => 0f, _ => 1f);
            Assert.That(plants.All(plant => plant.Variant < 3u));
            Assert.That(plants.Select(plant => plant.Variant).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void AKindThatBuildsEveryPlantGetsANumberOfItsOwnForEach()
        {
            foreach (var settings in new[] { Alone(20, 3f), new FloraScatterSettings() })
            {
                var plants = FloraScatter.Scatter(Area, settings, FloraScatter.EveryPlantItsOwn, 5u, _ => 0f, _ => 1f);
                Assert.That(plants.Count, Is.GreaterThan(1));
                Assert.That(plants.Select(plant => plant.Variant).Distinct().Count(), Is.EqualTo(plants.Count));
                Assert.That(plants.Any(plant => plant.Variant > ushort.MaxValue), "The numbers are not spread over 32 bits.");
            }
        }
    }
}
