using Logic.Level.Fragments;
using Logic.Level.InteractableObjects;
using UnityEngine;

namespace Logic.Balloon
{
    public sealed class BalloonCollision : MonoBehaviour
    {
        private const float RotationSliceDegrees = 15f;

        [SerializeField, Min(0.01f)] private float _radius = 0.34f;

        internal bool HasContact(FragmentSimulation fragments, Obstacle[] solids, Vector3 from, Vector3 to)
        {
            foreach (Obstacle solid in solids)
            {
                for (int i = 0; i < solid.SolidShapeCount; i++)
                {
                    if (solid.TryGetSolidHazard(i, out HazardSweep obstacle) && IntersectsSweep(from, to, obstacle, _radius))
                        return true;
                }
            }

            for (int i = 0; i < fragments.FragmentCount; i++)
            {
                if (HitsFragment(fragments, i, from, to))
                    return true;
            }

            return false;
        }

        internal bool HitsFragment(FragmentSimulation fragments, int index, Vector3 from, Vector3 to) =>
            fragments.TryGetHazard(index, out HazardSweep piece) && IntersectsSweep(from, to, piece, _radius);

        private static bool IntersectsSweep(Vector2 from, Vector2 to, HazardSweep piece, float radius)
        {
            // In the hazard's moving frame, a crossing can occur even if both end poses are clear.
            Vector2 start = from - (Vector2)piece.From;
            Vector2 end = to - (Vector2)piece.To;
            if (piece.SphereRadius > 0f)
            {
                float combinedRadius = radius + piece.SphereRadius;
                return DistanceToSegmentSquared(Vector2.zero, start, end) <= combinedRadius * combinedRadius;
            }

            float furthestCorner = piece.Center.magnitude + piece.Extents.magnitude;
            float broadRadius = furthestCorner + radius;
            if (DistanceToSegmentSquared(Vector2.zero, start, end) > broadRadius * broadRadius)
                return false;

            float angle = Quaternion.Angle(piece.FromRotation, piece.ToRotation);
            int slices = Mathf.Max(1, Mathf.CeilToInt(angle / RotationSliceDegrees));
            // Bound the maximum corner travel between each slice's midpoint orientation and either end.
            float padding = 2f * furthestCorner * Mathf.Sin(angle * Mathf.Deg2Rad / (4f * slices));
            for (int slice = 0; slice < slices; slice++)
            {
                float t0 = (float)slice / slices;
                float t1 = (float)(slice + 1) / slices;
                Quaternion rotation = Quaternion.Slerp(piece.FromRotation, piece.ToRotation, (t0 + t1) * 0.5f);
                Vector2 center = (Vector2)(rotation * piece.Center);
                Vector2 axis = (Vector2)(rotation * Vector3.right);
                if (axis.sqrMagnitude < 0.01f)
                    axis = (Vector2)(rotation * Vector3.up);
                axis.Normalize();
                Vector2 normal = new Vector2(-axis.y, axis.x);

                Vector2 x = (Vector2)(rotation * (Vector3.right * piece.Extents.x));
                Vector2 y = (Vector2)(rotation * (Vector3.up * piece.Extents.y));
                Vector2 z = (Vector2)(rotation * (Vector3.forward * piece.Extents.z));
                Vector2 extents = new Vector2(ProjectExtent(axis, x, y, z), ProjectExtent(normal, x, y, z));
                Vector2 a = IntoBoxSpace(Vector2.Lerp(start, end, t0) - center, axis, normal);
                Vector2 b = IntoBoxSpace(Vector2.Lerp(start, end, t1) - center, axis, normal);
                if (SweptCircleIntersectsBox(a, b, extents, radius + padding))
                    return true;
            }

            return false;
        }

        private static float ProjectExtent(Vector2 axis, Vector2 x, Vector2 y, Vector2 z) =>
            Mathf.Abs(Vector2.Dot(axis, x)) + Mathf.Abs(Vector2.Dot(axis, y)) + Mathf.Abs(Vector2.Dot(axis, z));

        private static Vector2 IntoBoxSpace(Vector2 value, Vector2 axis, Vector2 normal) =>
            new Vector2(Vector2.Dot(value, axis), Vector2.Dot(value, normal));

        private static bool SweptCircleIntersectsBox(Vector2 a, Vector2 b, Vector2 extents, float radius)
        {
            float radiusSquared = radius * radius;
            if (DistanceToBoxSquared(a, extents) <= radiusSquared || DistanceToBoxSquared(b, extents) <= radiusSquared)
                return true;

            Vector2 travel = b - a;
            float enter = 0f;
            float exit = 1f;
            if (ClipAxis(a.x, travel.x, extents.x, ref enter, ref exit) &&
                ClipAxis(a.y, travel.y, extents.y, ref enter, ref exit))
                return true;

            // If the center path misses the box, the closest pair includes an endpoint or a box corner.
            return DistanceToSegmentSquared(extents, a, b) <= radiusSquared ||
                   DistanceToSegmentSquared(-extents, a, b) <= radiusSquared ||
                   DistanceToSegmentSquared(new Vector2(extents.x, -extents.y), a, b) <= radiusSquared ||
                   DistanceToSegmentSquared(new Vector2(-extents.x, extents.y), a, b) <= radiusSquared;
        }

        private static bool ClipAxis(float start, float travel, float extent, ref float enter, ref float exit)
        {
            if (Mathf.Abs(travel) < 0.000001f)
                return Mathf.Abs(start) <= extent;

            float t0 = (-extent - start) / travel;
            float t1 = (extent - start) / travel;
            enter = Mathf.Max(enter, Mathf.Min(t0, t1));
            exit = Mathf.Min(exit, Mathf.Max(t0, t1));
            return enter <= exit;
        }

        private static float DistanceToBoxSquared(Vector2 point, Vector2 extents)
        {
            float x = Mathf.Max(Mathf.Abs(point.x) - extents.x, 0f);
            float y = Mathf.Max(Mathf.Abs(point.y) - extents.y, 0f);
            return x * x + y * y;
        }

        private static float DistanceToSegmentSquared(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float lengthSquared = delta.sqrMagnitude;
            float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - a, delta) / lengthSquared) : 0f;
            return (point - (a + delta * t)).sqrMagnitude;
        }
    }
}
