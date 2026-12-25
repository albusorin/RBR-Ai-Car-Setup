using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>Helpers for building the car out of Unity's built-in primitives.</summary>
    public static class Primitives
    {
        /// <summary>Creates a primitive without a collider, already coloured and placed in local space.</summary>
        public static Transform Create(
            PrimitiveType type, string name, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material, Quaternion? localRotation = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>()); // nothing here needs physics

            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            t.localRotation = localRotation ?? Quaternion.identity;
            t.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return t;
        }

        public static Transform CreateEmpty(string name, Transform parent, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        /// <summary>
        /// Stretches a Unity cylinder (2 units tall along Y, 1 unit wide) between two world points.
        /// Assumes the cylinder's parents are not scaled.
        /// </summary>
        public static void StretchBetween(Transform cylinder, Vector3 from, Vector3 to, float diameter)
        {
            Vector3 direction = to - from;
            float length = direction.magnitude;
            if (length < 1e-5f) return;

            cylinder.SetPositionAndRotation(
                (from + to) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, direction / length));
            cylinder.localScale = new Vector3(diameter, length * 0.5f, diameter);
        }
    }
}
