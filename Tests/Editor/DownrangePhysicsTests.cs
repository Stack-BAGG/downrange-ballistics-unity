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
            AssertRelNear(measuredShot.MvSdMps / BallisticMath.MetersPerFoot, 14.5, 1e-6, "measured SD override");
            AssertRelNear(measuredShot.HorizontalSigmaMoa, 0.85, 1e-6, "measured H sigma");
            AssertRelNear(measuredShot.VerticalSigmaMoa, 0.92, 1e-6, "measured V sigma");

            // Speed-only MeasuredOverride must preserve nominal dispersion rather than zeroing spread.
            MeasuredOverride speedOnly = new MeasuredOverride { Enabled = true, MeanMvFps = 2961.0, MvSdFps = 14.5 };
            EffectiveShot speedShot = BallisticMath.ResolveShot(in carbine, in rem223, null, speedOnly);
            Assert.AreEqual(Provenance.Measured, speedShot.Provenance);
            AssertRelNear(speedShot.MuzzleVelocityMps / BallisticMath.MetersPerFoot, 2961.0, 1e-6, "speed-only MV");
            AssertRelNear(speedShot.HorizontalSigmaMoa, baseShot.HorizontalSigmaMoa, 1e-6, "speed-only keeps H sigma");
            AssertRelNear(speedShot.VerticalSigmaMoa, baseShot.VerticalSigmaMoa, 1e-6, "speed-only keeps V sigma");

            // Dispersion-only MeasuredOverride applies without requiring MeanMvFps > 0.
            MeasuredOverride dispOnly = new MeasuredOverride { Enabled = true, HorizontalSigmaMoa = 0.55, VerticalSigmaMoa = 0.62 };
            EffectiveShot dispShot = BallisticMath.ResolveShot(in carbine, in rem223, null, dispOnly);
            Assert.AreEqual(Provenance.Measured, dispShot.Provenance);
            AssertRelNear(dispShot.MuzzleVelocityMps, baseShot.MuzzleVelocityMps, 1e-6, "disp-only keeps MV");
            AssertRelNear(dispShot.HorizontalSigmaMoa, 0.55, 1e-6, "disp-only H sigma");
            AssertRelNear(dispShot.VerticalSigmaMoa, 0.62, 1e-6, "disp-only V sigma");
        }

        [Test]
        public void LevelShots25To500YdMatchJsBallisticsReference()
        {
            var cases = new (double bc, double weightGr, double mvFps, double distYd, double dropIn, double windIn, double velFps, double tofS)[]
            {
                (0.120, 115.0, 1180.0,  25.0,  0.817,  0.391, 1104.10, 0.06578),
                (0.120, 115.0, 1180.0, 100.0, 14.775,  5.609,  956.64, 0.28611),
                (0.269,  55.0, 2960.0,  25.0,  0.127,  0.070, 2869.87, 0.02573),
                (0.269,  55.0, 2960.0, 100.0,  2.158,  1.161, 2610.19, 0.10795),
                (0.269,  55.0, 2960.0, 300.0, 23.442, 11.884, 1985.88, 0.37158),
                (0.269,  55.0, 2960.0, 500.0, 81.167, 38.214, 1467.41, 0.72388),
                (0.408, 150.0, 2820.0, 100.0,  2.311,  0.802, 2593.40, 0.11094),
                (0.408, 150.0, 2820.0, 300.0, 23.461,  7.849, 2172.66, 0.36375),
                (0.408, 150.0, 2820.0, 500.0, 74.467, 23.912, 1793.92, 0.66778),
                (0.578, 140.0, 2675.0, 100.0,  2.528,  0.603, 2518.95, 0.11557),
                (0.578, 140.0, 2675.0, 300.0, 24.758,  5.759, 2222.66, 0.36917),
                (0.578, 140.0, 2675.0, 500.0, 75.315, 17.053, 1946.88, 0.65764),
            };

            EnvironmentSpec env = EnvironmentSpec.SeaLevel;
            env.WindMps = new BallisticVec3(10.0 * 0.44704, 0.0, 0.0); // 10 mph full right crosswind (+X) while firing along +Z

            foreach (var c in cases)
            {
                EffectiveShot s = new EffectiveShot
                {
                    DragModel = DragModel.G1,
                    BcImperial = c.bc,
                    BulletMassKg = c.weightGr * BallisticMath.KgPerGrain,
                    MuzzleVelocityMps = c.mvFps * BallisticMath.MetersPerFoot,
                    PelletCount = 1
                };
                ProjectileState st = BallisticMath.InitProjectile(in s, BallisticVec3.Zero, new BallisticVec3(0, 0, 1), in env);
                double targetZ = c.distYd * BallisticMath.MetersPerYard;
                ProjectileState prev = st;
                while (st.Position.Z < targetZ && st.TimeS < 5.0)
                {
                    prev = st;
                    BallisticMath.StepRk4(ref st, in s, in env, 0.001);
                }
                double frac = (targetZ - prev.Position.Z) / (st.Position.Z - prev.Position.Z);
                double dropIn = -(prev.Position.Y + (st.Position.Y - prev.Position.Y) * frac) / BallisticMath.MetersPerInch;
                double windIn = (prev.Position.X + (st.Position.X - prev.Position.X) * frac) / BallisticMath.MetersPerInch;
                double velFps = (prev.SpeedMps + (st.SpeedMps - prev.SpeedMps) * frac) / BallisticMath.MetersPerFoot;
                double tofS = prev.TimeS + (st.TimeS - prev.TimeS) * frac;

                Assert.LessOrEqual(Math.Abs(dropIn - c.dropIn), Math.Max(0.02, c.dropIn * 0.003), $"drop {c.distYd}yd");
                Assert.LessOrEqual(Math.Abs(windIn - c.windIn), Math.Max(0.02, c.windIn * 0.005), $"wind {c.distYd}yd");
                AssertRelNear(velFps, c.velFps, 0.002, $"vel {c.distYd}yd");
                AssertRelNear(tofS, c.tofS, 0.002, $"tof {c.distYd}yd");
            }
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

            // Poncelet-inspired 4" Pine Wood (10 cm, H=85, kv=0.0019): stops .22 LR @ 25yd and strips >50% energy from .223 Rem in illustrative sim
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
