using System;
using System.Collections.Generic;

namespace StackBAGG.Downrange
{
    /// <summary>
    /// Zero-allocation double-precision 3D ballistics solver mirroring downrange-ballistics-core (C++17).
    /// </summary>
    public static class BallisticMath
    {
        public const double Gravity = 9.80665;
        public const double RAir = 287.05;
        public const double GammaAir = 1.4;
        public const double LapseRate = 0.0065;
        public const double SeaLevelPa = 101325.0;
        public const double StdSeaLevelK = 288.15;
        public const double MinStratosphereK = 216.65;
        public const double BcToSi = 703.0696;
        public const double MetersPerFoot = 0.3048;
        public const double MetersPerYard = 0.9144;
        public const double MetersPerInch = 0.0254;
        public const double KgPerGrain = 0.00006479891;
        public const double MoaToRad = 0.0002908882086657216;

        private const double PressureExp = Gravity / (RAir * LapseRate);

        public static AtmosphereState AtmosphereAt(in EnvironmentSpec env, double heightAboveGroundM)
        {
            double tGround = Math.Max(MinStratosphereK, env.GroundTempC + 273.15);
            double pGround = env.PressurePaOverride;
            if (pGround <= 0.0)
            {
                if (env.ElevationM == 0.0)
                {
                    pGround = SeaLevelPa;
                }
                else
                {
                    double ratio = Math.Max(0.1, 1.0 - (LapseRate * env.ElevationM) / StdSeaLevelK);
                    pGround = SeaLevelPa * Math.Pow(ratio, PressureExp);
                }
            }

            double temp = Math.Max(MinStratosphereK, tGround - LapseRate * heightAboveGroundM);
            double pressure = pGround * Math.Pow(temp / tGround, PressureExp);
            double density = pressure / (RAir * temp);
            double sound = Math.Sqrt(GammaAir * RAir * temp);

            return new AtmosphereState
            {
                DensityKgM3 = density,
                SpeedOfSoundMps = sound,
                PressurePa = pressure,
                TemperatureK = temp
            };
        }

        public static EffectiveShot ResolveShot(
            in FirearmSpec firearm,
            in AmmoSpec ammo,
            IReadOnlyList<ModSpec> mods = null,
            MeasuredOverride? measured = null)
        {
            double barrelIn = firearm.BarrelLengthIn > 0.0 ? firearm.BarrelLengthIn : ammo.TestBarrelIn;
            double sightHeightIn = firearm.SightHeightIn >= 0.0 ? firearm.SightHeightIn : 0.0;
            double totalMassKg = firearm.MassKg > 0.0 ? firearm.MassKg : 1.0;
            double mvDeltaFps = 0.0;
            double gasRecoilMult = 1.0;
            double dispMult = 1.0;
            double patternMult = 1.0;
            AudioTag audio = AudioTag.Standard;

            if (mods != null)
            {
                for (int i = 0; i < mods.Count; i++)
                {
                    ModSpec m = mods[i];
                    totalMassKg += m.DeltaMassKg;
                    if (m.OverrideBarrelLengthIn > 0.0) barrelIn = m.OverrideBarrelLengthIn;
                    if (m.OverrideSightHeightIn >= 0.0) sightHeightIn = m.OverrideSightHeightIn;
                    mvDeltaFps += m.MuzzleVelocityDeltaFps;
                    if (m.GasRecoilMultiplier > 0.0) gasRecoilMult *= m.GasRecoilMultiplier;
                    if (m.DispersionMultiplier > 0.0) dispMult *= m.DispersionMultiplier;
                    if (m.PatternSpreadMultiplier > 0.0) patternMult *= m.PatternSpreadMultiplier;
                    if (m.AudioTag != AudioTag.Standard) audio = m.AudioTag;
                }
            }

            totalMassKg = Math.Max(0.15, totalMassKg);
            gasRecoilMult = Clamp(gasRecoilMult, 0.1, 1.5);

            double effMvFps = ammo.MuzzleVelocityFps
                              + (barrelIn - ammo.TestBarrelIn) * ammo.VelocityPerInchFps
                              + mvDeltaFps;
            effMvFps = Math.Max(100.0, effMvFps);

            double effSdFps = Math.Max(0.0, ammo.MvSdFps);
            double fDisp = Math.Max(0.0, firearm.BaseDispersionMoa);
            double aDisp = Math.Max(0.0, ammo.AmmoDispersionMoa);
            double baseSigma = Math.Sqrt(fDisp * fDisp + aDisp * aDisp);
            double hSigmaMoa = baseSigma * dispMult;
            double vSigmaMoa = baseSigma * dispMult;
            Provenance prov = Provenance.Nominal;

            if (measured.HasValue && measured.Value.Enabled)
            {
                MeasuredOverride mo = measured.Value;
                bool applied = false;
                if (mo.MeanMvFps > 0.0)
                {
                    effMvFps = mo.MeanMvFps;
                    applied = true;
                }
                if (mo.MvSdFps > 0.0)
                {
                    effSdFps = mo.MvSdFps;
                    applied = true;
                }
                if (mo.HorizontalSigmaMoa > 0.0)
                {
                    hSigmaMoa = mo.HorizontalSigmaMoa;
                    applied = true;
                }
                if (mo.VerticalSigmaMoa > 0.0)
                {
                    vSigmaMoa = mo.VerticalSigmaMoa;
                    applied = true;
                }
                if (applied)
                {
                    prov = Provenance.Measured;
                }
            }

            int pellets = Math.Max(1, ammo.PelletCount);
            double mvMps = effMvFps * MetersPerFoot;
            double bulletMassKg = Math.Max(1e-6, ammo.BulletWeightGr * KgPerGrain);
            double totalEjectaMassKg = bulletMassKg * pellets;
            double powderMassKg = Math.Max(0.0, ammo.PowderChargeGr * KgPerGrain);
            double gasVelMps = ammo.GasVelocityMps > 0.0 ? ammo.GasVelocityMps : 1220.0;

            double impulseNs = totalEjectaMassKg * mvMps + gasRecoilMult * powderMassKg * gasVelMps;
            double recoilVelMps = impulseNs / totalMassKg;
            double recoilEnergyJ = 0.5 * totalMassKg * recoilVelMps * recoilVelMps;

            return new EffectiveShot
            {
                DragModel = ammo.DragModel,
                BcImperial = ammo.BcImperial > 0.0 ? ammo.BcImperial : 0.1,
                BulletMassKg = bulletMassKg,
                BulletDiameterM = Math.Max(0.001, ammo.BulletDiameterIn * MetersPerInch),
                MuzzleVelocityMps = mvMps,
                MvSdMps = effSdFps * MetersPerFoot,
                EffectiveBarrelIn = barrelIn,
                EffectiveSightHeightM = sightHeightIn * MetersPerInch,
                TotalFirearmMassKg = totalMassKg,
                HorizontalSigmaMoa = hSigmaMoa,
                VerticalSigmaMoa = vSigmaMoa,
                PatternSigmaMoa = Math.Max(0.0, ammo.BasePatternMoa) * patternMult,
                PelletCount = pellets,
                Recoil = new RecoilResult
                {
                    ImpulseNs = impulseNs,
                    VelocityMps = recoilVelMps,
                    EnergyJ = recoilEnergyJ
                },
                AudioTag = audio,
                Provenance = prov
            };
        }

        public static ProjectileState InitProjectile(
            in EffectiveShot shot,
            in BallisticVec3 muzzlePos,
            in BallisticVec3 aimDir,
            in EnvironmentSpec env)
        {
            BallisticVec3 dir = aimDir.Normalized;
            ProjectileState st = new ProjectileState
            {
                Position = muzzlePos,
                Velocity = dir * shot.MuzzleVelocityMps,
                TimeS = 0.0,
                Active = true
            };
            RefreshTelemetry(ref st, in shot, in env);
            return st;
        }

        public static ProjectileState SampleShot(
            in EffectiveShot shot,
            in BallisticVec3 muzzlePos,
            in BallisticVec3 aimDir,
            in EnvironmentSpec env,
            ulong seed,
            int pelletIndex = 0)
        {
            BallisticVec3 forward = aimDir.Normalized;
            BallisticVec3 upRef = Math.Abs(forward.Y) < 0.9
                ? new BallisticVec3(0.0, 1.0, 0.0)
                : new BallisticVec3(1.0, 0.0, 0.0);
            BallisticVec3 right = BallisticVec3.Cross(forward, upRef).Normalized;
            BallisticVec3 up = BallisticVec3.Cross(right, forward);

            ulong shotRng = seed ^ 0xa0761d6478bd642fUL;
            BoxMuller(ref shotRng, out double zv, out _);
            double mvMps = Math.Max(30.0, shot.MuzzleVelocityMps + zv * shot.MvSdMps);

            BoxMuller(ref shotRng, out double zGunX, out double zGunY);
            double angX = zGunX * shot.HorizontalSigmaMoa * MoaToRad;
            double angY = zGunY * shot.VerticalSigmaMoa * MoaToRad;

            if (shot.PelletCount > 1 && shot.PatternSigmaMoa > 0.0)
            {
                ulong pelletRng = seed ^ ((ulong)(pelletIndex + 1) * 0x9e3779b97f4a7c15UL);
                BoxMuller(ref pelletRng, out double zpX, out double zpY);
                double pRad = shot.PatternSigmaMoa * 0.5 * MoaToRad;
                angX += zpX * pRad;
                angY += zpY * pRad;
            }

            BallisticVec3 dir = (forward + right * Math.Tan(angX) + up * Math.Tan(angY)).Normalized;
            EffectiveShot sampled = shot;
            sampled.MuzzleVelocityMps = mvMps;
            return InitProjectile(in sampled, in muzzlePos, in dir, in env);
        }

        public static StepResult StepRk4(
            ref ProjectileState state,
            in EffectiveShot shot,
            in EnvironmentSpec env,
            double dtS,
            double groundYM = double.NegativeInfinity)
        {
            StepResult res = new StepResult
            {
                PrevPosition = state.Position,
                NextPosition = state.Position
            };
            if (!state.Active || dtS <= 0.0) return res;

            bool wasSupersonic = state.IsSupersonic;
            BallisticVec3 p1 = state.Position;
            BallisticVec3 v1 = state.Velocity;
            BallisticVec3 a1 = Accel3D(in p1, in v1, in shot, in env);

            BallisticVec3 p2 = p1 + v1 * (dtS * 0.5);
            BallisticVec3 v2 = v1 + a1 * (dtS * 0.5);
            BallisticVec3 a2 = Accel3D(in p2, in v2, in shot, in env);

            BallisticVec3 p3 = p1 + v2 * (dtS * 0.5);
            BallisticVec3 v3 = v1 + a2 * (dtS * 0.5);
            BallisticVec3 a3 = Accel3D(in p3, in v3, in shot, in env);

            BallisticVec3 p4 = p1 + v3 * dtS;
            BallisticVec3 v4 = v1 + a3 * dtS;
            BallisticVec3 a4 = Accel3D(in p4, in v4, in shot, in env);

            BallisticVec3 nextP = p1 + (v1 + v2 * 2.0 + v3 * 2.0 + v4) * (dtS / 6.0);
            BallisticVec3 nextV = v1 + (a1 + a2 * 2.0 + a3 * 2.0 + a4) * (dtS / 6.0);

            if (!double.IsNegativeInfinity(groundYM) && nextP.Y <= groundYM && p1.Y > groundYM)
            {
                double f = (p1.Y - groundYM) / (p1.Y - nextP.Y);
                state.Position = p1 + (nextP - p1) * f;
                state.Position.Y = groundYM;
                state.Velocity = v1 + (nextV - v1) * f;
                state.TimeS += dtS * f;
                state.Active = false;
                res.Landed = true;
            }
            else
            {
                state.Position = nextP;
                state.Velocity = nextV;
                state.TimeS += dtS;
                if (!double.IsNegativeInfinity(groundYM) && state.Position.Y <= groundYM)
                {
                    state.Position.Y = groundYM;
                    state.Active = false;
                    res.Landed = true;
                }
            }

            RefreshTelemetry(ref state, in shot, in env);
            res.NextPosition = state.Position;
            res.CrossedTransonic = wasSupersonic && !state.IsSupersonic;
            return res;
        }

        public static TrajectorySummary SimulateToGround(
            in EffectiveShot shot,
            in EnvironmentSpec env,
            double elevationDeg,
            double muzzleHeightM = 5.0 * MetersPerFoot,
            double dtS = 0.01)
        {
            double rad = elevationDeg * (Math.PI / 180.0);
            BallisticVec3 dir = Math.Abs(elevationDeg - 90.0) < 1e-9
                ? new BallisticVec3(0.0, 1.0, 0.0)
                : new BallisticVec3(Math.Cos(rad), Math.Sin(rad), 0.0);

            ProjectileState st = InitProjectile(in shot, new BallisticVec3(0.0, muzzleHeightM, 0.0), in dir, in env);
            double apex = st.Position.Y;

            const int maxSteps = 200000;
            for (int i = 0; i < maxSteps && st.Active; i++)
            {
                StepRk4(ref st, in shot, in env, dtS, 0.0);
                if (st.Position.Y > apex) apex = st.Position.Y;
            }

            return new TrajectorySummary
            {
                DistanceM = st.Position.X,
                LateralDriftM = st.Position.Z,
                TimeS = st.TimeS,
                ApexM = apex,
                LandingSpeedMps = st.SpeedMps,
                LandingEnergyJ = st.KineticEnergyJ
            };
        }

        public static ImpactResult EvaluateImpact(
            in ProjectileState state,
            in EffectiveShot shot,
            in BallisticVec3 surfaceNormal,
            in SurfaceSpec surface,
            ulong seed)
        {
            ImpactResult res = default;
            double speed = state.Velocity.Magnitude;
            if (speed <= 1e-6) return res;

            BallisticVec3 inDir = state.Velocity * (1.0 / speed);
            BallisticVec3 n = surfaceNormal.Normalized;
            if (BallisticVec3.Dot(inDir, n) > 0.0) n = n * -1.0;

            double cosIncidence = Clamp(-BallisticVec3.Dot(inDir, n), 0.0, 1.0);
            double grazingDeg = Math.Asin(cosIncidence) * (180.0 / Math.PI);
            double impactEnergy = 0.5 * shot.BulletMassKg * speed * speed;
            res.ImpactEnergyJ = impactEnergy;
            res.GrazingAngleDeg = grazingDeg;

            if (grazingDeg <= surface.RicochetMaxGrazingDeg && surface.RicochetSpeedRetention > 0.0)
            {
                BallisticVec3 refl = (inDir - n * (2.0 * BallisticVec3.Dot(inDir, n))).Normalized;
                double outSpeed = speed * Clamp(surface.RicochetSpeedRetention, 0.05, 0.95);
                res.Outcome = ImpactOutcome.Ricocheted;
                res.OutVelocity = refl * outSpeed;
                res.RemainingEnergyJ = 0.5 * shot.BulletMassKg * outSpeed * outSpeed;
                return res;
            }

            double radiusCm = (shot.BulletDiameterM * 100.0) * 0.5;
            double areaCm2 = Math.Max(0.05, Math.PI * radiusCm * radiusCm);
            double effThicknessCm = surface.ThicknessCm / Math.Max(0.25, cosIncidence);
            double dragTerm = Math.Max(0.0, surface.DragJPerCm2Mps2) * speed * speed;
            double requiredJ = (surface.HardnessJPerCm2 + dragTerm) * areaCm2 * (effThicknessCm / 5.0);

            if (impactEnergy > requiredJ)
            {
                double remJ = impactEnergy - requiredJ;
                double outSpeed = Math.Sqrt((2.0 * remJ) / Math.Max(1e-6, shot.BulletMassKg));
                ulong rng = seed ^ 0x517cc1b727220a95UL;
                BoxMuller(ref rng, out double zx, out double zy);
                double scatterRad = surface.ExitScatterDeg * (Math.PI / 180.0) * 0.5;
                BallisticVec3 upRef = Math.Abs(inDir.Y) < 0.9
                    ? new BallisticVec3(0.0, 1.0, 0.0)
                    : new BallisticVec3(1.0, 0.0, 0.0);
                BallisticVec3 right = BallisticVec3.Cross(inDir, upRef).Normalized;
                BallisticVec3 up = BallisticVec3.Cross(right, inDir);
                BallisticVec3 exitDir = (inDir + right * (zx * scatterRad) + up * (zy * scatterRad)).Normalized;
                res.Outcome = ImpactOutcome.Penetrated;
                res.OutVelocity = exitDir * outSpeed;
                res.RemainingEnergyJ = remJ;
                return res;
            }

            res.Outcome = ImpactOutcome.Stopped;
            res.OutVelocity = BallisticVec3.Zero;
            res.RemainingEnergyJ = 0.0;
            return res;
        }

        private static BallisticVec3 Accel3D(
            in BallisticVec3 pos,
            in BallisticVec3 vel,
            in EffectiveShot shot,
            in EnvironmentSpec env)
        {
            AtmosphereState atmo = AtmosphereAt(in env, pos.Y);
            BallisticVec3 vRel = vel - env.WindMps;
            double speed = vRel.Magnitude;
            if (speed <= 1e-9 || shot.BcImperial <= 0.0)
            {
                return new BallisticVec3(0.0, -Gravity, 0.0);
            }

            double mach = speed / atmo.SpeedOfSoundMps;
            double cd = DragTables.Cd(shot.DragModel, mach);
            double k = ((atmo.DensityKgM3 * Math.PI) / 8.0) * cd * (speed / (shot.BcImperial * BcToSi));
            return new BallisticVec3(-k * vRel.X, -Gravity - k * vRel.Y, -k * vRel.Z);
        }

        private static void RefreshTelemetry(ref ProjectileState st, in EffectiveShot shot, in EnvironmentSpec env)
        {
            st.SpeedMps = st.Velocity.Magnitude;
            AtmosphereState atmo = AtmosphereAt(in env, st.Position.Y);
            st.Mach = st.SpeedMps / atmo.SpeedOfSoundMps;
            st.KineticEnergyJ = 0.5 * shot.BulletMassKg * st.SpeedMps * st.SpeedMps;
            st.IsSupersonic = st.Mach >= 1.0;
        }

        private static ulong SplitMix64(ref ulong x)
        {
            ulong z = (x += 0x9e3779b97f4a7c15UL);
            z = (z ^ (z >> 30)) * 0xbf58476d1ce4e5b9UL;
            z = (z ^ (z >> 27)) * 0x94d049bb133111ebUL;
            return z ^ (z >> 31);
        }

        private static double Uniform01(ref ulong state)
        {
            return ((SplitMix64(ref state) >> 11) + 0.5) * (1.0 / 9007199254740992.0);
        }

        private static void BoxMuller(ref ulong state, out double z0, out double z1)
        {
            double u1 = Uniform01(ref state);
            double u2 = Uniform01(ref state);
            double r = Math.Sqrt(-2.0 * Math.Log(u1));
            double theta = 2.0 * Math.PI * u2;
            z0 = r * Math.Cos(theta);
            z1 = r * Math.Sin(theta);
        }

        private static double Clamp(double value, double min, double max) =>
            value < min ? min : (value > max ? max : value);
    }
}
