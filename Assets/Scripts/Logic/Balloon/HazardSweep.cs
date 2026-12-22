using UnityEngine;

namespace Logic.Balloon
{
    internal readonly struct HazardSweep
    {
        internal readonly Vector3 From;
        internal readonly Vector3 To;
        internal readonly Quaternion FromRotation;
        internal readonly Quaternion ToRotation;
        internal readonly Vector3 Center;
        internal readonly Vector3 Extents;
        internal readonly float SphereRadius;

        internal HazardSweep(Vector3 from, Vector3 to, Quaternion fromRotation, Quaternion toRotation,
            Vector3 center, Vector3 extents)
        {
            From = from;
            To = to;
            FromRotation = fromRotation;
            ToRotation = toRotation;
            Center = center;
            Extents = extents;
            SphereRadius = 0f;
        }

        internal HazardSweep(Vector3 from, Vector3 to, float sphereRadius)
        {
            From = from;
            To = to;
            FromRotation = ToRotation = Quaternion.identity;
            Center = Extents = Vector3.zero;
            SphereRadius = sphereRadius;
        }
    }
}
