#nullable disable
using System;
using System.Reflection;
using Assets.Scripts.Craft;
using Assets.Scripts.Craft.Parts;
using Assets.Scripts.Craft.Parts.Modifiers;
using Assets.Scripts.Craft.Parts.Modifiers.Weapons;
using Assets.Scripts.Craft.Parts.Modifiers.XR;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace JointFixer
{
    [BepInPlugin("com.simpleplanes2.jointfixer", "JointFixer", "1.6.0")]
    public class JointFixerPlugin : BaseUnityPlugin
    {
        public const float BaseMaxForce = 40000f;
        public const float BaseSpring = 400000f;
        public const float BaseDamper = 40f;

        public static ConfigEntry<bool> EnableMod;
        public static ConfigEntry<bool> ScaleWithAttachedMass;
        public static ConfigEntry<float> MinBodyMassForSolver;
        public static ConfigEntry<float> MaxRotatorAndDetacherMassRatio;
        public static ConfigEntry<float> MaxSolverMassFloorCap;
        public static ConfigEntry<bool> LockFixedJointMotions;
        public static ConfigEntry<float> FixedJointMultiplier;
        public static ConfigEntry<float> RotatorTorqueMultiplier;
        public static ConfigEntry<float> RotatorDamperMultiplier;
        public static ConfigEntry<float> PistonForceMultiplier;
        public static ConfigEntry<float> PistonDamperMultiplier;

        private void Awake()
        {
            EnableMod = Config.Bind("General", "EnableMod", true,
                "Enable or disable JointFixer.");

            ScaleWithAttachedMass = Config.Bind("General", "ScaleWithAttachedMass", true,
                "Scale drive force, spring, and damper based on attached body mass.");

            MinBodyMassForSolver = Config.Bind("General", "MinBodyMassForSolver", 0.05f,
                "Minimum Rigidbody mass floor (0.05 = 5 kg) for target part bodies.");

            MaxRotatorAndDetacherMassRatio = Config.Bind("General", "MaxRotatorAndDetacherMassRatio", 20f,
                "Max allowed mass ratio across rotator, detacher, and piston joints.");

            MaxSolverMassFloorCap = Config.Bind("General", "MaxSolverMassFloorCap", 25f,
                "Upper cap (25 = 2,500 kg) when raising a light body to reduce mass disparity.");

            LockFixedJointMotions = Config.Bind("FixedJoints", "LockFixedJointMotions", true,
                "Lock all 6 DOFs on weapon and detacher joints instead of leaving them as Free springs.");

            FixedJointMultiplier = Config.Bind("FixedJoints", "FixedJointMultiplier", 2f,
                "Multiplier on the 40k force / 400k spring / 40 damper baseline for weapons and detachers.");

            RotatorTorqueMultiplier = Config.Bind("Rotators", "RotatorTorqueMultiplier", 4f,
                "Multiplier on the 40k force / 400k spring baseline for rotators and hinges.");

            RotatorDamperMultiplier = Config.Bind("Rotators", "RotatorDamperMultiplier", 40f,
                "Multiplier on the 40 damper baseline for rotators and hinges.");

            PistonForceMultiplier = Config.Bind("Pistons", "PistonForceMultiplier", 4f,
                "Multiplier on the 40k force / 400k spring baseline for pistons.");

            PistonDamperMultiplier = Config.Bind("Pistons", "PistonDamperMultiplier", 40f,
                "Multiplier on the 40 damper baseline for pistons.");

            var harmony = new Harmony("com.simpleplanes2.jointfixer");
            harmony.PatchAll(typeof(JointFixerPlugin).Assembly);
            Logger.LogInfo("JointFixer 1.6.0 loaded.");
        }

        internal static bool InvolvesControlBase(PartConnection connection)
        {
            if (connection == null) return false;
            return (connection.PartA != null && connection.PartA.GetModifier<ControlBaseData>() != null)
                || (connection.PartB != null && connection.PartB.GetModifier<ControlBaseData>() != null);
        }

        internal static bool IsTargetPart(PartData part)
        {
            if (part == null) return false;
            return part.GetModifier<ExplosiveWeaponBaseData>() != null
                || part.GetModifier<RocketPodData>() != null
                || part.GetModifier<GunData>() != null
                || part.GetModifier<DetacherData>() != null
                || part.GetModifier<JointRotatorData>() != null
                || part.GetModifier<PistonData>() != null;
        }

        internal static bool IsTargetConnection(PartConnection connection)
        {
            if (connection == null) return false;
            if (InvolvesControlBase(connection)) return false;
            return IsTargetPart(connection.PartA) || IsTargetPart(connection.PartB);
        }

        internal static void EnforceDisparityMassRatio(Rigidbody rbA, Rigidbody rbB)
        {
            if (rbA == null || rbB == null || MaxRotatorAndDetacherMassRatio.Value <= 1f)
                return;

            float heavy = Mathf.Max(rbA.mass, rbB.mass);
            float minAllowedLight = Mathf.Min(heavy / MaxRotatorAndDetacherMassRatio.Value, MaxSolverMassFloorCap.Value);

            if (rbA.mass < minAllowedLight)
                rbA.mass = minAllowedLight;
            if (rbB.mass < minAllowedLight)
                rbB.mass = minAllowedLight;
        }

        internal static float ComputeMassFactor(Rigidbody bodyA, Rigidbody bodyB)
        {
            if (!ScaleWithAttachedMass.Value)
                return 1f;

            float massA = bodyA != null ? bodyA.mass : 1f;
            float massB = bodyB != null ? bodyB.mass : 1f;
            float lightMass = Mathf.Min(massA, massB);
            return Mathf.Clamp(lightMass / 0.5f, 1f, 50f);
        }

        internal static JointDrive BuildRotatorDrive(float massFactor, float userDamperMult = 1f)
        {
            float inertiaFactor = Mathf.Pow(massFactor, 1.25f);
            return new JointDrive
            {
                maximumForce = BaseMaxForce * RotatorTorqueMultiplier.Value * inertiaFactor,
                positionSpring = BaseSpring * RotatorTorqueMultiplier.Value * inertiaFactor,
                positionDamper = BaseDamper * RotatorDamperMultiplier.Value * inertiaFactor * userDamperMult
            };
        }

        internal static JointDrive BuildPistonDrive(float massFactor)
        {
            float inertiaFactor = Mathf.Pow(massFactor, 1.25f);
            return new JointDrive
            {
                maximumForce = BaseMaxForce * PistonForceMultiplier.Value * inertiaFactor,
                positionSpring = BaseSpring * PistonForceMultiplier.Value * inertiaFactor,
                positionDamper = BaseDamper * PistonDamperMultiplier.Value * inertiaFactor
            };
        }

        internal static JointDrive BuildDampedDrive(float multiplier)
        {
            return new JointDrive
            {
                maximumForce = BaseMaxForce * multiplier,
                positionSpring = BaseSpring * multiplier,
                positionDamper = BaseDamper * multiplier
            };
        }
    }

    [HarmonyPatch(typeof(BodyScript), "InitializeRigidBody")]
    public static class BodyMassFloorPatch
    {
        [HarmonyPostfix]
        public static void Postfix(BodyScript __instance)
        {
            if (!JointFixerPlugin.EnableMod.Value || __instance?.RigidBody == null)
                return;

            if (__instance.RigidBodyGroup?.Parts == null)
                return;

            bool hasTarget = false;
            for (int i = 0; i < __instance.RigidBodyGroup.Parts.Count; i++)
            {
                PartData p = __instance.RigidBodyGroup.Parts[i];
                if (p == null) continue;
                if (p.GetModifier<ControlBaseData>() != null)
                    return;
                if (JointFixerPlugin.IsTargetPart(p))
                    hasTarget = true;
            }

            if (!hasTarget)
                return;

            Rigidbody rb = __instance.RigidBody.PhysxRigidBody;
            if (rb != null && rb.mass < JointFixerPlugin.MinBodyMassForSolver.Value)
            {
                rb.mass = JointFixerPlugin.MinBodyMassForSolver.Value;
            }
        }
    }

    [HarmonyPatch(typeof(Assets.Scripts.Craft.Parts.Assembly), "CreateBodyJoint")]
    public static class CreateBodyJointPatch
    {
        private static readonly FieldInfo JointsListField =
            typeof(BodyJoint).GetField("_joints", BindingFlags.NonPublic | BindingFlags.Instance);

        [HarmonyPostfix]
        public static void Postfix(PartConnection partConnection, BodyScript bodyA, BodyScript bodyB, ref BodyJoint __result)
        {
            if (!JointFixerPlugin.EnableMod.Value || __result == null)
                return;

            if (!JointFixerPlugin.IsTargetConnection(partConnection))
                return;

            var jointsList = JointsListField?.GetValue(__result) as System.Collections.IList;
            if (jointsList == null || jointsList.Count == 0)
                return;

            bool hasPiston = partConnection.PartA.GetModifier<PistonData>() != null
                          || partConnection.PartB.GetModifier<PistonData>() != null;
            bool hasRotator = partConnection.PartA.GetModifier<JointRotatorData>() != null
                           || partConnection.PartB.GetModifier<JointRotatorData>() != null;
            bool hasDetacher = partConnection.PartA.GetModifier<DetacherData>() != null
                            || partConnection.PartB.GetModifier<DetacherData>() != null;
            bool isWeaponOrDetacher = hasDetacher
                                   || partConnection.PartA.GetModifier<ExplosiveWeaponBaseData>() != null
                                   || partConnection.PartB.GetModifier<ExplosiveWeaponBaseData>() != null
                                   || partConnection.PartA.GetModifier<RocketPodData>() != null
                                   || partConnection.PartB.GetModifier<RocketPodData>() != null
                                   || partConnection.PartA.GetModifier<GunData>() != null
                                   || partConnection.PartB.GetModifier<GunData>() != null;

            Rigidbody rbA = bodyA?.RigidBody?.PhysxRigidBody;
            Rigidbody rbB = bodyB?.RigidBody?.PhysxRigidBody;

            if (hasRotator || hasDetacher || hasPiston)
            {
                JointFixerPlugin.EnforceDisparityMassRatio(rbA, rbB);
            }

            float massFactor = JointFixerPlugin.ComputeMassFactor(rbA, rbB);

            foreach (object entry in jointsList)
            {
                if (entry == null) continue;
                var jointProp = entry.GetType().GetProperty("Joint", BindingFlags.Public | BindingFlags.Instance);
                ConfigurableJoint joint = jointProp?.GetValue(entry) as ConfigurableJoint;
                if (joint == null) continue;

                if (rbA != null && rbA.solverIterations < 60) rbA.solverIterations = 60;
                if (rbB != null && rbB.solverIterations < 60) rbB.solverIterations = 60;

                bool isHinge = joint.angularXMotion == ConfigurableJointMotion.Free
                            && joint.angularYMotion == ConfigurableJointMotion.Locked
                            && joint.angularZMotion == ConfigurableJointMotion.Locked;

                if (isHinge && hasPiston)
                {
                    JointDrive pDrive = JointFixerPlugin.BuildPistonDrive(massFactor);
                    joint.xDrive = pDrive;
                    joint.yDrive = pDrive;
                    joint.zDrive = pDrive;
                    joint.breakForce = float.PositiveInfinity;
                    joint.breakTorque = float.PositiveInfinity;
                }
                else if (isHinge || hasRotator)
                {
                    joint.angularXDrive = JointFixerPlugin.BuildRotatorDrive(massFactor, 1f);
                }
                else
                {
                    JointDrive fixedDrive = JointFixerPlugin.BuildDampedDrive(JointFixerPlugin.FixedJointMultiplier.Value * massFactor);
                    joint.xDrive = fixedDrive;
                    joint.yDrive = fixedDrive;
                    joint.zDrive = fixedDrive;
                    joint.angularXDrive = fixedDrive;
                    joint.angularYZDrive = fixedDrive;

                    if (isWeaponOrDetacher)
                    {
                        joint.breakForce = float.PositiveInfinity;
                        joint.breakTorque = float.PositiveInfinity;
                    }

                    if (JointFixerPlugin.LockFixedJointMotions.Value)
                    {
                        joint.xMotion = ConfigurableJointMotion.Locked;
                        joint.yMotion = ConfigurableJointMotion.Locked;
                        joint.zMotion = ConfigurableJointMotion.Locked;
                        joint.angularXMotion = ConfigurableJointMotion.Locked;
                        joint.angularYMotion = ConfigurableJointMotion.Locked;
                        joint.angularZMotion = ConfigurableJointMotion.Locked;
                        joint.projectionMode = JointProjectionMode.None;
                    }
                    else
                    {
                        joint.projectionMode = JointProjectionMode.PositionAndRotation;
                        joint.projectionDistance = 0.05f;
                        joint.projectionAngle = 2f;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(JointRotatorScript), "SetupJoint")]
    public static class JointRotatorSetupPatch
    {
        private static readonly FieldInfo JointField =
            typeof(JointRotatorScript).GetField("_joint", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo FreeSpinField =
            typeof(JointRotatorScript).GetField("_freeSpin", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo FloppyField =
            typeof(JointRotatorScript).GetField("_floppyJoint", BindingFlags.NonPublic | BindingFlags.Instance);

        [HarmonyPostfix]
        public static void Postfix(JointRotatorScript __instance)
        {
            if (!JointFixerPlugin.EnableMod.Value || __instance == null)
                return;

            bool freeSpin = (bool)(FreeSpinField?.GetValue(__instance) ?? false);
            bool floppy = (bool)(FloppyField?.GetValue(__instance) ?? false);
            if (freeSpin || floppy)
                return;

            ConfigurableJoint joint = JointField?.GetValue(__instance) as ConfigurableJoint;
            if (joint == null)
                return;

            Rigidbody rbA = joint.GetComponent<Rigidbody>();
            Rigidbody rbB = joint.connectedBody;

            JointFixerPlugin.EnforceDisparityMassRatio(rbA, rbB);
            float massFactor = JointFixerPlugin.ComputeMassFactor(rbA, rbB);

            float userDamperMult = __instance.JointRotator != null ? Mathf.Max(0.01f, __instance.JointRotator.DamperMultiplier) : 1f;
            joint.angularXDrive = JointFixerPlugin.BuildRotatorDrive(massFactor, userDamperMult);
        }
    }
}
