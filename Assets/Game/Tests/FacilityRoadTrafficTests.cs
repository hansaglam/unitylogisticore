using LogistiCore.Facility;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace LogistiCore.Tests
{
    /// <summary>
    /// The cars that pass on the main road (<see cref="FacilityPassingCars"/>): a light traffic that never meets a truck, for
    /// every ramp count, and costs no allocation.
    /// </summary>
    public class FacilityRoadTrafficTests
    {
        const float Frame = 1f / 30f;

        static FacilityTruckYard Yard(int ramps)
        {
            return new FacilityTruckYard(FacilityLoopTimings.Default, new FakeFacilityContract(), ramps);
        }

        [Test]
        public void Cars_NeverTouchATruck_AndKeepComing([NUnit.Framework.Range(2, 5)] int ramps)
        {
            const float minutes = 10f;
            var yard = Yard(ramps);
            var cars = new FacilityPassingCars(2, 7u);
            var closest = float.MaxValue;
            for (var i = 0; i < minutes * 60f / Frame; i++)
            {
                yard.Step(Frame);
                cars.Step(Frame, cars.IsDue && FacilityPassingCars.RoadIsClear(yard));
                for (var c = 0; c < cars.Count; c++)
                {
                    if (!cars.IsDriving(c))
                        continue;
                    var car = cars.CarBox(c, yard.Routes);
                    for (var t = 0; t < FacilityTruckYard.MaxTrucks; t++)
                    {
                        if (!yard.IsTruckActive(t))
                            continue;
                        yard.TruckBoxes(t, out var trailer, out var cab);
                        closest = Mathf.Min(closest, Mathf.Min(car.Gap(trailer), car.Gap(cab)));
                    }

                    for (var o = 0; o < c; o++)
                        Assert.IsTrue(!cars.IsDriving(o) || Mathf.Abs(cars.CarY(o) - cars.CarY(c)) > 20f, "cars keep their distance");
                }
            }

            Assert.Greater(closest, 0.5f, ramps + " ramps: a car never comes closer to a truck than the lanes are apart");
            Assert.That(cars.Started, Is.InRange((int)(minutes * 1.5f), (int)(minutes * 6f)), ramps + " ramps: light traffic, every 10 to 40 seconds");
        }

        [Test]
        public void Trucks_AreNotHeldUpByCars()
        {
            var alone = Yard(5);
            var together = Yard(5);
            var cars = new FacilityPassingCars(2, 7u);
            for (var i = 0; i < 300f / Frame; i++)
            {
                alone.Step(Frame);
                together.Step(Frame);
                cars.Step(Frame, FacilityPassingCars.RoadIsClear(together));
            }

            Assert.AreEqual(alone.TrucksServed, together.TrucksServed);
        }

        [Test]
        public void ACarThatMayNotStart_Waits_AndOneOnTheRoadGoesOn()
        {
            var cars = new FacilityPassingCars(1, 1u);
            cars.Step(FacilityPassingCars.FirstGapSeconds + 0.1f, false);
            Assert.IsTrue(cars.IsDue);
            cars.Step(1f, false);
            Assert.IsFalse(cars.IsDriving(0));
            cars.Step(0.1f, true);
            Assert.IsTrue(cars.IsDriving(0));
            Assert.AreEqual(FacilityPassingCars.StartY, cars.CarY(0));
            cars.Step(1f, false);
            Assert.AreEqual(FacilityPassingCars.StartY - FacilityPassingCars.Speed, cars.CarY(0), 0.001f);
            for (var i = 0; i < 20; i++)
                cars.Step(1f, false);
            Assert.IsFalse(cars.IsDriving(0), "gone at the far end");
        }

        [Test]
        public void Traffic_ShowsOnlyDrivingCars_WithoutAllocating()
        {
            var loop = new GameObject("Loop");
            var road = new GameObject("Traffic");
            try
            {
                var driver = loop.AddComponent<FacilityTruckLoopDriver>();
                var pool = new Transform[2];
                for (var i = 0; i < pool.Length; i++)
                {
                    pool[i] = new GameObject("Car").transform;
                    pool[i].SetParent(road.transform, false);
                    pool[i].gameObject.SetActive(false);
                }

                var traffic = road.AddComponent<FacilityRoadTraffic>();
                traffic.Configure(driver, pool);
                traffic.Tick(Frame);
                Assert.IsFalse(pool[0].gameObject.activeSelf);

                // Straight to the cars (the quality setting may be Low on the machine that runs this).
                traffic.Traffic.Step(FacilityPassingCars.FirstGapSeconds, false);
                traffic.Traffic.Step(Frame, true);
                traffic.Tick(Frame);
                Assert.IsTrue(pool[0].gameObject.activeSelf);
                Assert.IsFalse(pool[1].gameObject.activeSelf);
                Assert.AreEqual(driver.Routes.ToWorld(new Vector2(driver.Routes.CarLaneX, 0f)).x, pool[0].position.x, 0.001f, "in the northbound lane");
                Assert.That(() => traffic.Tick(Frame), Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(road);
                Object.DestroyImmediate(loop);
            }
        }
    }
}
