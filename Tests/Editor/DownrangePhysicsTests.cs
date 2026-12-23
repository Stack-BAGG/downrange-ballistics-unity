using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace StackBAGG.Downrange.Tests
{
    public class DownrangePhysicsTests
    {
        private const string GoldenPath = "Packages/com.stackbagg.downrange/Tests/Editor/golden-trajectories.json";

        [Test]
        public void All39GoldenVectorsMatchCoreCppWithin001Percent()
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(GoldenPath);
            string json = asset != null ? asset.text : File.ReadAllText(Path.GetFullPath(GoldenPath));
            GoldenVectorsJson doc = JsonUtility.FromJson<GoldenVectorsJson>(json);

            Assert.IsNotNull(doc);
            Assert.IsNotNull(doc.vectors);
            Assert.AreEqual(39, doc.vectors.Length, "Expected 13 starter loads x 3 environments.");

            foreach (GoldenVectorEntry v in doc.vectors)
            {
                EffectiveShot shot = new EffectiveShot
                {
                    DragModel = CatalogParsing.ParseDragModel(v.drag_model),
                    BcImperial = v.bc_imperial,
                    BulletMassKg = 115.0 * BallisticMath.KgPerGrain,
                    BulletDiameterM = 0.355 * BallisticMath.MetersPerInch,
                    MuzzleVelocityMps = v.muzzle_fps * BallisticMath.MetersPerFoot,
                    PelletCount = 1
                };

                EnvironmentSpec env = EnvironmentSpec.SeaLevel;
                if (v.environment_id == "denver-summer")
                {
                    env.ElevationM = 5000.0 * BallisticMath.MetersPerFoot;
                    env.GroundTempC = 30.0;
                }
                else if (v.environment_id == "sea-level-crosswind-15mph")
                {
                    env.WindMps = new BallisticVec3(0.0, 0.0, 6.7056);
                }

                TrajectorySummary actual = BallisticMath.SimulateToGround(in shot, in env, v.angle_deg, 5.0 * BallisticMath.MetersPerFoot, 0.01);
                double actualDistYd = actual.DistanceM / BallisticMath.MetersPerYard;
                double actualDriftYd = actual.LateralDriftM / BallisticMath.MetersPerYard;
                double actualApexFt = actual.ApexM / BallisticMath.MetersPerFoot;
                double actualLandingFps = actual.LandingSpeedMps / BallisticMath.MetersPerFoot;

                AssertRelNear(actualDistYd, v.distance_yd, 0.0001, $"{v.ammo_id}/{v.environment_id} distance");
                AssertRelNear(actual.TimeS, v.time_s, 0.0001, $"{v.ammo_id}/{v.environment_id} time");
                AssertRelNear(actualApexFt, v.apex_ft, 0.0001, $"{v.ammo_id}/{v.environment_id} apex");
                AssertRelNear(actualLandingFps, v.landing_fps, 0.0001, $"{v.ammo_id}/{v.environment_id} landing fps");

                if (Math.Abs(v.lateral_drift_yd) > 0.1)
                {
                    AssertRelNear(actualDriftYd, v.lateral_drift_yd, 0.0002, $"{v.ammo_id}/{v.environment_id} crosswind drift");
                }
                else
                {
                    Assert.LessOrEqual(Math.Abs(actualDriftYd), 1e-6);
                }
            }
        }

        [Test]
        public void ComposableResolverAppliesBarrelModsRecoilAndMeasuredOverride()
        {
            FirearmSpec carbine = new FirearmSpec
            {
                BarrelLengthIn = 16.0,
                TwistRateIn = 7.0,
                MassKg = 3.1,
                SightHeightIn = 2.6,
                BaseDispersionMoa = 0.48
            };
            AmmoSpec rem223 = new AmmoSpec
            {
                DragModel = DragModel.G1,
                BcImperial = 0.269,
                BulletWeightGr = 55.0,
                BulletDiameterIn = 0.224,
                MuzzleVelocityFps = 3240.0,
                MvSdFps = 26.0,
                TestBarrelIn = 24.0,
                VelocityPerInchFps = 35.0,
                PowderChargeGr = 25.0,
                GasVelocityMps = 1430.0,
                PelletCount = 1,
                AmmoDispersionMoa = 0.42
            };

            EffectiveShot baseShot = BallisticMath.ResolveShot(in carbine, in rem223);
            AssertRelNear(baseShot.MuzzleVelocityMps / BallisticMath.MetersPerFoot, 2960.0, 0.001, "16in barrel scaling");
            AssertRelNear(baseShot.HorizontalSigmaMoa, Math.Sqrt(0.48 * 0.48 + 0.42 * 0.42), 1e-6, "1-axis sigma quadrature");
            Assert.AreEqual(Provenance.Nominal, baseShot.Provenance);
            Assert.Greater(baseShot.Recoil.ImpulseNs, 3.5);

            ModSpec suppressor = ModSpec.Default;
            suppressor.DeltaMassKg = 0.42;
            suppressor.MuzzleVelocityDeltaFps = 20.0;
            suppressor.GasRecoilMultiplier = 0.72;
            suppressor.AudioTag = AudioTag.Suppressed;

            EffectiveShot supShot = BallisticMath.ResolveShot(in carbine, in rem223, new[] { suppressor });
            Assert.Greater(supShot.MuzzleVelocityMps, baseShot.MuzzleVelocityMps);
            Assert.Less(supShot.Recoil.EnergyJ, baseShot.Recoil.EnergyJ);
            Assert.AreEqual(AudioTag.Suppressed, supShot.AudioTag);

            MeasuredOverride measured = new MeasuredOverride
            {
                Enabled = true,
                MeanMvFps = 2961.0,
                MvSdFps = 14.5,
                HorizontalSigmaMoa = 0.85,
                VerticalSigmaMoa = 0.92
            };
            EffectiveShot measuredShot = BallisticMath.ResolveShot(in carbine, in rem223, null, measured);
            Assert.AreEqual(Provenance.Measured, measuredShot.Provenance);
            AssertRelNear(measuredShot.MuzzleVelocityMps / BallisticMath.MetersPerFoot, 2961.0, 1e-6, "measured MV override");
        }

        [Test]
        public void DeterministicDispersionAndSurfacePenetrationRicochetWork()
        {
            EffectiveShot buck = new EffectiveShot
            {
                DragModel = DragModel.GS,
                BcImperial = 0.0717401286,
                BulletMassKg = 54.7 * BallisticMath.KgPerGrain,
                BulletDiameterM = 0.33 * BallisticMath.MetersPerInch,
                MuzzleVelocityMps = 1325.0 * BallisticMath.MetersPerFoot,
                MvSdMps = 25.0 * BallisticMath.MetersPerFoot,
                HorizontalSigmaMoa = 2.0,
                VerticalSigmaMoa = 2.0,
                PatternSigmaMoa = 30.0,
                PelletCount = 8
            };
            EnvironmentSpec env = EnvironmentSpec.SeaLevel;
            ProjectileState p0a = BallisticMath.SampleShot(in buck, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env, 42UL, 0);
            ProjectileState p0b = BallisticMath.SampleShot(in buck, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env, 42UL, 0);
            ProjectileState p1 = BallisticMath.SampleShot(in buck, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env, 42UL, 1);

            Assert.AreEqual(p0a.Velocity.X, p0b.Velocity.X, 1e-12);
            Assert.AreEqual(p0a.Velocity.Y, p0b.Velocity.Y, 1e-12);
            Assert.IsTrue(Math.Abs(p0a.Velocity.X - p1.Velocity.X) > 1e-6 || Math.Abs(p0a.Velocity.Y - p1.Velocity.Y) > 1e-6);

            // Surface physics: 9mm penetrates drywall, stops on perpendicular AR500 steel, ricochets at shallow grazing angle.
            EffectiveShot s9 = new EffectiveShot
            {
                DragModel = DragModel.G1,
                BcImperial = 0.12,
                BulletMassKg = 115.0 * BallisticMath.KgPerGrain,
                BulletDiameterM = 0.355 * BallisticMath.MetersPerInch,
                MuzzleVelocityMps = 1180.0 * BallisticMath.MetersPerFoot,
                PelletCount = 1
            };
            ProjectileState st = BallisticMath.InitProjectile(in s9, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env);
            ImpactResult drywall = BallisticMath.EvaluateImpact(in st, in s9, new BallisticVec3(0, 0, -1), SurfaceSpec.Drywall, 99UL);
            Assert.AreEqual(ImpactOutcome.Penetrated, drywall.Outcome);

            ImpactResult steel = BallisticMath.EvaluateImpact(in st, in s9, new BallisticVec3(0, 0, -1), SurfaceSpec.Ar500Steel, 99UL);
            Assert.AreEqual(ImpactOutcome.Stopped, steel.Outcome);

            ImpactResult ricochet = BallisticMath.EvaluateImpact(in st, in s9, new BallisticVec3(0, 0.9961947, -0.0871557), SurfaceSpec.Ar500Steel, 99UL);
            Assert.AreEqual(ImpactOutcome.Ricocheted, ricochet.Outcome);
            Assert.Greater(ricochet.OutVelocity.Y, 0.0);

            // Poncelet 4" Pine Wood (10 cm, H=85, kv=0.0019): stops .22 LR @ 25yd, lets 9mm pierce, strips >50% energy from .223 Rem
            SurfaceSpec pine4In = new SurfaceSpec
            {
                HardnessJPerCm2 = 85.0,
                ThicknessCm = 10.0,
                RicochetMaxGrazingDeg = 0.0,
                RicochetSpeedRetention = 0.0,
                ExitScatterDeg = 2.6,
                DragJPerCm2Mps2 = 0.0019
            };
            EffectiveShot s22Lr = new EffectiveShot
            {
                BulletMassKg = 40.0 * BallisticMath.KgPerGrain,
                BulletDiameterM = 0.223 * BallisticMath.MetersPerInch,
                MuzzleVelocityMps = 1140.0 * BallisticMath.MetersPerFoot,
                PelletCount = 1
            };
            ProjectileState st22 = BallisticMath.InitProjectile(in s22Lr, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env);
            Assert.AreEqual(ImpactOutcome.Stopped, BallisticMath.EvaluateImpact(in st22, in s22Lr, new BallisticVec3(0, 0, -1), in pine4In, 99UL).Outcome);

            EffectiveShot s223 = new EffectiveShot
            {
                BulletMassKg = 55.0 * BallisticMath.KgPerGrain,
                BulletDiameterM = 0.224 * BallisticMath.MetersPerInch,
                MuzzleVelocityMps = 2630.0 * BallisticMath.MetersPerFoot,
                PelletCount = 1
            };
            ProjectileState st223 = BallisticMath.InitProjectile(in s223, new BallisticVec3(0, 1.5, 0), new BallisticVec3(0, 0, 1), in env);
            ImpactResult hitPine223 = BallisticMath.EvaluateImpact(in st223, in s223, new BallisticVec3(0, 0, -1), in pine4In, 99UL);
            Assert.AreEqual(ImpactOutcome.Penetrated, hitPine223.Outcome);
            Assert.Less(hitPine223.RemainingEnergyJ, hitPine223.ImpactEnergyJ * 0.50);
        }

        private static void AssertRelNear(double actual, double expected, double relTol, string label)
        {
            double delta = Math.Abs(actual / expected - 1.0);
            Assert.LessOrEqual(delta, relTol, $"{label}: actual={actual:F4}, expected={expected:F4}, delta={delta * 100.0:F4}%");
        }
    }
}
