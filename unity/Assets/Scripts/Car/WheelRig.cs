using RbrSetup.Core.Setup;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// One corner of the car. The hierarchy is set up so the visualizer only changes local transforms:
    /// <code>
    /// Corner_FL            at the contact patch: X = track width, Z = axle position
    ///   SteerPivot         yaw   → toe
    ///     CamberPivot      roll  → camber (pivots on the ground)
    ///       Wheel          lifted by the wheel radius
    ///         Tyre, Rim, CamberMarker, ToeMarker
    /// </code>
    /// The top mount is a child of the body; the strut and spring are re-aligned between the wheel
    /// carrier and the top mount by UpdateStrut, after both ends have moved.
    /// </summary>
    public sealed class WheelRig : MonoBehaviour
    {
        public Corner Corner { get; private set; }

        /// <summary>-1 for left wheels, +1 for right wheels (Unity +X is the car's right).</summary>
        public float Side => Corner.IsLeft() ? -1f : 1f;

        public Transform SteerPivot { get; private set; }
        public Transform CamberPivot { get; private set; }
        public Transform Tyre { get; private set; }
        public Transform Strut { get; private set; }
        public CoilSpring Spring { get; private set; }
        public Transform TopMount { get; private set; }

        /// <summary>Where the strut meets the wheel carrier, in CamberPivot space.</summary>
        public Vector3 StrutBottomLocal { get; private set; }

        /// <summary>Corner position as built from CarDimensions, before any setup offsets.</summary>
        public Vector3 BaseLocalPosition { get; private set; }

        /// <summary>Top mount position in body space as built, before any setup offsets.</summary>
        public Vector3 TopMountBaseLocal { get; private set; }

        internal void Initialize(
            Corner corner, Transform steerPivot, Transform camberPivot, Transform tyre,
            Transform strut, CoilSpring spring, Transform topMount, Vector3 strutBottomLocal)
        {
            Corner = corner;
            SteerPivot = steerPivot;
            CamberPivot = camberPivot;
            Tyre = tyre;
            Strut = strut;
            Spring = spring;
            TopMount = topMount;
            StrutBottomLocal = strutBottomLocal;
            BaseLocalPosition = transform.localPosition;
            TopMountBaseLocal = topMount.localPosition;
            UpdateStrut();
        }

        /// <summary>
        /// Places the wheel. Angles use the usual setup conventions, so the caller doesn't need to
        /// care which side the wheel is on:
        /// </summary>
        /// <param name="outward">Metres the wheel moves away from the centre line (track width change).</param>
        /// <param name="forward">Metres the wheel moves towards the front of the car (wheelbase change).</param>
        /// <param name="camberDegrees">Negative = top of the wheel leans in.</param>
        /// <param name="toeInDegrees">Positive = front of the wheel points in.</param>
        public void ApplyPose(float outward, float forward, float camberDegrees, float toeInDegrees)
        {
            var offset = new Vector3(Side * outward, 0f, forward);
            transform.localPosition = BaseLocalPosition + offset;

            // The top mount moves with the wheel, so the strut keeps its angle.
            if (TopMount != null) TopMount.localPosition = TopMountBaseLocal + offset;

            // Both rotations point "in" towards +X on the left and -X on the right, hence -Side.
            SteerPivot.localRotation = Quaternion.Euler(0f, -Side * toeInDegrees, 0f);
            CamberPivot.localRotation = Quaternion.Euler(0f, 0f, -Side * camberDegrees);
        }

        /// <summary>Re-aligns the strut and spring between the wheel carrier and the top mount.</summary>
        public void UpdateStrut()
        {
            if (Strut == null) return;

            Vector3 bottom = CamberPivot.TransformPoint(StrutBottomLocal);
            Vector3 top = TopMount.position;
            Primitives.StretchBetween(Strut, bottom, top, 0.05f);

            // The coil sits on the upper part of the strut, from the spring seat to the top mount.
            Spring.SetEnds(Vector3.Lerp(bottom, top, 0.4f), Vector3.Lerp(bottom, top, 0.97f));
        }
    }
}
