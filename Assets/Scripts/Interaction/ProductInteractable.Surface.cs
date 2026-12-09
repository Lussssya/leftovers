using UnityEngine;

namespace Leftovers
{
    public partial class ProductInteractable
    {
        Mesh surfaceMesh;
        Vector3[] surfaceVertices;
        int[] surfaceTriangles;

        // Compare the visible surfaces only when two solid pickup shapes overlap on screen.
        internal float SurfaceDistance(Ray ray, float colliderDistance)
        {
            if (surfaceMesh == null)
            {
                MeshFilter model = GetComponent<MeshFilter>();
                if (model == null || model.sharedMesh == null || !model.sharedMesh.isReadable)
                    return colliderDistance;

                surfaceMesh = model.sharedMesh;
                surfaceVertices = surfaceMesh.vertices;
                surfaceTriangles = surfaceMesh.triangles;
            }

            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            Vector3 origin = toLocal.MultiplyPoint3x4(ray.origin);
            // Keep the direction unnormalized so distances stay in world units.
            Vector3 direction = toLocal.MultiplyVector(ray.direction);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < surfaceTriangles.Length; i += 3)
            {
                Vector3 a = surfaceVertices[surfaceTriangles[i]];
                Vector3 ab = surfaceVertices[surfaceTriangles[i + 1]] - a;
                Vector3 ac = surfaceVertices[surfaceTriangles[i + 2]] - a;

                // Möller–Trumbore ray/triangle intersection.
                Vector3 cross = Vector3.Cross(direction, ac);
                float determinant = Vector3.Dot(ab, cross);
                if (Mathf.Abs(determinant) < 1e-9f) continue;

                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, cross) / determinant;
                if (u < 0f || u > 1f) continue;

                Vector3 perpendicular = Vector3.Cross(offset, ab);
                float v = Vector3.Dot(direction, perpendicular) / determinant;
                if (v < 0f || u + v > 1f) continue;

                float distance = Vector3.Dot(ac, perpendicular) / determinant;
                if (distance >= 0f && distance < nearest) nearest = distance;
            }

            return nearest;
        }
    }
}
