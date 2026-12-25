using System;
using UnityEngine;

namespace StackBAGG.Downrange
{
    public enum DragModel
    {
        G1 = 0,
        G7 = 1,
        GS = 2
    }

    public enum Provenance
    {
        Nominal = 0,
        Measured = 1
    }

    public enum AudioTag
    {
        Standard = 0,
        Suppressed = 1,
        Braked = 2
    }

    public enum ImpactOutcome
    {
        Stopped = 0,
        Penetrated = 1,
        Ricocheted = 2
    }

    [Serializable]
    public struct BallisticVec3
    {
        public double X;
        public double Y;
        public double Z;

        public BallisticVec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static BallisticVec3 Zero => new BallisticVec3(0.0, 0.0, 0.0);

        public static BallisticVec3 FromUnity(Vector3 v) => new BallisticVec3(v.x, v.y, v.z);
        public Vector3 ToUnity() => new Vector3((float)X, (float)Y, (float)Z);

        public static BallisticVec3 operator +(BallisticVec3 a, BallisticVec3 b) =>
            new BallisticVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static BallisticVec3 operator -(BallisticVec3 a, BallisticVec3 b) =>
            new BallisticVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static BallisticVec3 operator *(BallisticVec3 a, double s) =>
            new BallisticVec3(a.X * s, a.Y * s, a.Z * s);

        public double Magnitude => Math.Sqrt(X * X + Y * Y + Z * Z);

        public BallisticVec3 Normalized
        {
            get
            {
                double len = Magnitude;
                return len <= 1e-12 ? new BallisticVec3(1.0, 0.0, 0.0) : new BallisticVec3(X / len, Y / len, Z / len);
            }
        }

        public static double Dot(BallisticVec3 a, BallisticVec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static BallisticVec3 Cross(BallisticVec3 a, BallisticVec3 b) =>
            new BallisticVec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
    }

    public struct AtmosphereState
    {
        public double DensityKgM3;
        public double SpeedOfSoundMps;
        public double PressurePa;
        public double TemperatureK;
    }

    [Serializable]
    public struct EnvironmentSpec
    {
        public double ElevationM;
        public double GroundTempC;
        public double PressurePaOverride;
        public BallisticVec3 WindMps;

        public static EnvironmentSpec SeaLevel => new EnvironmentSpec
        {
            ElevationM = 0.0,
            GroundTempC = 15.0,
            PressurePaOverride = 0.0,
            WindMps = BallisticVec3.Zero
        };
    }

    [Serializable]
    public struct AmmoSpec
    {
        public DragModel DragModel;
        public double BcImperial;
        public double BulletWeightGr;
        public double BulletDiameterIn;
        public double MuzzleVelocityFps;
        public double MvSdFps;
        public double TestBarrelIn;
        public double VelocityPerInchFps;
        public double PowderChargeGr;
        public double GasVelocityMps;
        public int PelletCount;
        [Tooltip("1-axis angular standard deviation (sigma) in MOA; expected 5-shot Extreme Spread ~ 3.06 * hypot(BaseDispersionMoa, AmmoDispersionMoa).")]
        public double AmmoDispersionMoa;
        public double BasePatternMoa;
    }

    [Serializable]
    public struct FirearmSpec
    {
        public double BarrelLengthIn;
        public double TwistRateIn;
        public double MassKg;
        public double SightHeightIn;
        [Tooltip("1-axis angular standard deviation (sigma) in MOA; combined in quadrature with AmmoDispersionMoa.")]
        public double BaseDispersionMoa;
    }

    [Serializable]
    public struct ModSpec
    {
        public double DeltaMassKg;
        public double OverrideBarrelLengthIn;
        public double OverrideTwistRateIn;
        public double OverrideSightHeightIn;
        public double MuzzleVelocityDeltaFps;
        public double GasRecoilMultiplier;
        public double DispersionMultiplier;
        public double PatternSpreadMultiplier;
        public AudioTag AudioTag;

        public static ModSpec Default => new ModSpec
        {
            OverrideTwistRateIn = -1.0,
            OverrideSightHeightIn = -1.0,
            GasRecoilMultiplier = 1.0,
            DispersionMultiplier = 1.0,
            PatternSpreadMultiplier = 1.0,
            AudioTag = AudioTag.Standard
        };
    }

    [Serializable]
    public struct MeasuredOverride
    {
        public bool Enabled;
        public double MeanMvFps;
        public double MvSdFps;
        public double HorizontalSigmaMoa;
        public double VerticalSigmaMoa;
    }

    public struct RecoilResult
    {
        public double ImpulseNs;
        public double VelocityMps;
        public double EnergyJ;
    }

    public struct EffectiveShot
    {
        public DragModel DragModel;
        public double BcImperial;
        public double BulletMassKg;
        public double BulletDiameterM;
        public double MuzzleVelocityMps;
        public double MvSdMps;
        public double EffectiveBarrelIn;
        public double EffectiveSightHeightM;
        public double TotalFirearmMassKg;
        public double HorizontalSigmaMoa;
        public double VerticalSigmaMoa;
        public double PatternSigmaMoa;
        public int PelletCount;
        public RecoilResult Recoil;
        public AudioTag AudioTag;
        public Provenance Provenance;
    }

    public struct ProjectileState
    {
        public BallisticVec3 Position;
        public BallisticVec3 Velocity;
        public double TimeS;
        public double SpeedMps;
        public double Mach;
        public double KineticEnergyJ;
        public bool IsSupersonic;
        public bool Active;
    }

    public struct StepResult
    {
        public BallisticVec3 PrevPosition;
        public BallisticVec3 NextPosition;
        public bool CrossedTransonic;
        public bool Landed;
    }

    [Serializable]
    public struct SurfaceSpec
    {
        public double HardnessJPerCm2;
        public double ThicknessCm;
        public double RicochetMaxGrazingDeg;
        public double RicochetSpeedRetention;
        public double ExitScatterDeg;
        [Tooltip("Optional Poncelet-inspired velocity-squared drag term (J / (cm^2 * (m/s)^2), per 5 cm reference thickness). Default 0 uses static hardness only.")]
        public double DragJPerCm2Mps2;

        public static SurfaceSpec Drywall => new SurfaceSpec
        {
            HardnessJPerCm2 = 40.0,
            ThicknessCm = 1.27,
            RicochetMaxGrazingDeg = 0.0,
            RicochetSpeedRetention = 0.0,
            ExitScatterDeg = 1.5,
            DragJPerCm2Mps2 = 0.0
        };

        public static SurfaceSpec PineWood => new SurfaceSpec
        {
            HardnessJPerCm2 = 85.0,
            ThicknessCm = 5.0,
            RicochetMaxGrazingDeg = 5.0,
            RicochetSpeedRetention = 0.35,
            ExitScatterDeg = 3.0,
            DragJPerCm2Mps2 = 0.0019
        };

        public static SurfaceSpec Ar500Steel => new SurfaceSpec
        {
            HardnessJPerCm2 = 6000.0,
            ThicknessCm = 1.0,
            RicochetMaxGrazingDeg = 15.0,
            RicochetSpeedRetention = 0.6,
            ExitScatterDeg = 2.0
        };

        public static SurfaceSpec DirtBerm => new SurfaceSpec
        {
            HardnessJPerCm2 = 4000.0,
            ThicknessCm = 100.0,
            RicochetMaxGrazingDeg = 4.0,
            RicochetSpeedRetention = 0.25,
            ExitScatterDeg = 5.0
        };
    }

    public struct ImpactResult
    {
        public ImpactOutcome Outcome;
        public BallisticVec3 OutVelocity;
        public double ImpactEnergyJ;
        public double RemainingEnergyJ;
        public double GrazingAngleDeg;
    }

    public struct TrajectorySummary
    {
        public double DistanceM;
        public double LateralDriftM;
        public double TimeS;
        public double ApexM;
        public double LandingSpeedMps;
        public double LandingEnergyJ;
    }
}
