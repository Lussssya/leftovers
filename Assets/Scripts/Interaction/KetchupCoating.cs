using UnityEngine;

namespace Leftovers
{
    // One coverage mask per ingredient. Extra squeezes reuse the same texture and material.
    internal sealed class KetchupCoating
    {
        const int Resolution = 32;
        readonly Color32[] pixels = new Color32[Resolution * Resolution];
        readonly Vector2[] points = new Vector2[Resolution * Resolution];
        readonly bool[] onIngredient = new bool[Resolution * Resolution];
        readonly Texture2D mask;
        readonly Material material;
        bool hasDrySurface = true;

        public KetchupCoating(MeshRenderer layer, Transform sandwich)
        {
            Mesh mesh = layer.GetComponent<MeshFilter>().sharedMesh;
            Bounds bounds = mesh.bounds;
            MarkFootprint(mesh, bounds);
            Matrix4x4 toSandwich = sandwich.worldToLocalMatrix * layer.localToWorldMatrix;
            for (int z = 0; z < Resolution; z++)
            {
                for (int x = 0; x < Resolution; x++)
                {
                    int i = z * Resolution + x;
                    Vector3 local = new Vector3(
                        bounds.min.x + bounds.size.x * (x + 0.5f) / Resolution, bounds.max.y,
                        bounds.min.z + bounds.size.z * (z + 0.5f) / Resolution);
                    Vector3 point = toSandwich.MultiplyPoint3x4(local);
                    points[i] = new Vector2(point.x, point.z);
                }
            }

            mask = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false, true);
            mask.wrapMode = TextureWrapMode.Clamp;
            mask.SetPixels32(pixels);
            mask.Apply();
            material = new Material(Resources.Load<Shader>("KetchupCoating"));
            material.mainTexture = mask;
            material.SetVector("_Footprint", new Vector4(bounds.min.x, bounds.min.z, 1f / bounds.size.x, 1f / bounds.size.z));
            // The ingredient meshes each have one submesh. The second pass follows it when the cheese melts.
            layer.sharedMaterials = new[] { layer.sharedMaterial, material };
        }

        // Mark pixels under the mesh so squeezes skip holes in the cheese and corners around round slices.
        void MarkFootprint(Mesh mesh, Bounds bounds)
        {
            Vector3[] vertices = mesh.vertices;
            Vector2[] projected = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                projected[i] = new Vector2((vertices[i].x - bounds.min.x) / bounds.size.x,
                    (vertices[i].z - bounds.min.z) / bounds.size.z) * Resolution;
            }

            int[] triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector2 a = projected[triangles[i]];
                Vector2 b = projected[triangles[i + 1]];
                Vector2 c = projected[triangles[i + 2]];
                // Upward-facing triangles wind clockwise in the XZ plane.
                if (Cross(b - a, c - a) >= 0f) continue;
                Vector2 min = Vector2.Min(a, Vector2.Min(b, c));
                Vector2 max = Vector2.Max(a, Vector2.Max(b, c));
                for (int z = Mathf.CeilToInt(min.y - 0.5f); z <= max.y - 0.5f; z++)
                {
                    for (int x = Mathf.CeilToInt(min.x - 0.5f); x <= max.x - 0.5f; x++)
                    {
                        Vector2 sample = new Vector2(x + 0.5f, z + 0.5f);
                        if (Cross(b - a, sample - a) <= 0f && Cross(c - b, sample - b) <= 0f &&
                            Cross(a - c, sample - c) <= 0f) onIngredient[z * Resolution + x] = true;
                    }
                }
            }
        }

        static float Cross(Vector2 a, Vector2 b)
        {
            return a.x * b.y - a.y * b.x;
        }

        public void FindNearestDryPoint(Vector2 aim, ref float closest, ref Vector2 center)
        {
            if (!hasDrySurface) return;
            hasDrySurface = false;
            for (int i = 0; i < points.Length; i++)
            {
                if (!onIngredient[i] || pixels[i].a >= 128) continue;
                hasDrySurface = true;
                float distance = (points[i] - aim).sqrMagnitude;
                if (distance >= closest) continue;
                closest = distance;
                center = points[i];
            }
        }

        public void Paint(Vector2 center, float radius)
        {
            bool changed = false;
            for (int i = 0; i < points.Length; i++)
            {
                float distance = Vector2.Distance(points[i], center);
                if (distance >= radius) continue;
                byte alpha = (byte)(255f * Mathf.Clamp01((1f - distance / radius) * 5f));
                if (alpha <= pixels[i].a) continue;
                pixels[i].a = alpha;
                changed = true;
            }

            if (!changed) return;
            mask.SetPixels32(pixels);
            mask.Apply();
        }

        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(mask);
        }
    }
}
