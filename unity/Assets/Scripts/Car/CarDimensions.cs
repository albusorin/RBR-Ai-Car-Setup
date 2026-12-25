using System;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Base geometry of the primitive car, in metres. These are neutral defaults for a rally car;
    /// from Milestone 5 the setup values move the wheels and body relative to them.
    /// Unity axes: +X right, +Y up, +Z forward. The midpoint between the axles is at Z = 0.
    /// </summary>
    [Serializable]
    public sealed class CarDimensions
    {
        [Header("Wheels")]
        [Tooltip("Distance between front and rear axle.")]
        public float wheelbase = 2.50f;
        [Tooltip("Centre line to front wheel centre.")]
        public float frontHalfTrack = 0.78f;
        [Tooltip("Centre line to rear wheel centre.")]
        public float rearHalfTrack = 0.78f;
        public float wheelRadius = 0.32f;
        public float wheelWidth = 0.22f;

        [Header("Body")]
        public float bodyLength = 4.00f;
        public float bodyWidth = 1.40f;
        public float bodyHeight = 0.60f;
        [Tooltip("Gap between the ground and the bottom of the body.")]
        public float groundClearance = 0.20f;
        [Tooltip("Moves the body forward (+) or back (-) relative to the axle midpoint.")]
        public float bodyOffset = 0.05f;

        [Header("Cabin")]
        public float cabinLength = 1.90f;
        public float cabinWidth = 1.30f;
        public float cabinHeight = 0.52f;
        public float cabinOffset = -0.25f;

        [Header("Suspension")]
        [Tooltip("Height of the strut top mounts above the ground.")]
        public float topMountHeight = 0.72f;
        [Tooltip("How far the top mounts sit inboard of the wheel centre.")]
        public float topMountInset = 0.22f;

        public float FrontAxleZ => wheelbase * 0.5f;
        public float RearAxleZ => -wheelbase * 0.5f;
    }
}
