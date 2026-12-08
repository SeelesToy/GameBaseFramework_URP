using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Editor-only, deterministic authoring source for the low-poly OG Kush prop.</summary>
[InitializeOnLoad]
public static class OGKushModelBuilder
{
    private const string Root = "Assets/GameMain/Res/Prefabs/Drugs/OG Kush";
    private const string MeshPath = Root + "/Models/OG_Kush_Mesh.asset";
    private const string MaterialPath = Root + "/Materials/OG_Kush.mat";
    private const string TexturePath = Root + "/Textures/OG_Kush_Albedo.png";
    private const string PrefabPath = Root + "/OG_Kush.prefab";
    private const string RequestPath = "Library/OGKushBuild.request";
    private const string ResultPath = "Library/OGKushBuild.result";
    private const int TileSize = 32;
    private const int AtlasColumns = 32;
    private static bool building;

    private struct Face
    {
        public Vector3 a, b, c;
        public int kind;
        public Face(Vector3 a, Vector3 b, Vector3 c, int kind)
        { this.a = a; this.b = b; this.c = c; this.kind = kind; }
    }

    [Serializable]
    private class BuildResult
    {
        public bool success;
        public string message;
        public int triangles;
        public int vertices;
        public int leafCount;
        public Vector3 boundsSize;
        public Vector3 boundsCenter;
        public string shader;
        public string prefab;
        public string preview;
        public bool dependenciesValid;
    }

    static OGKushModelBuilder()
    {
        EditorApplication.delayCall += TryRequestedBuild;
    }

    private static void TryRequestedBuild()
    {
        if (!File.Exists(RequestPath) || building) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryRequestedBuild;
            return;
        }
        File.Delete(RequestPath);
        Build();
    }

    [MenuItem("Tools/Art/OG Kush/Rebuild Model")]
    public static void Build()
    {
        if (building) return;
        building = true;
        GameObject root = null;
        var result = new BuildResult { prefab = PrefabPath, preview = "Library/OGKushPreview.png" };
        try
        {
            EnsureFolder(Root + "/Models");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Textures");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("The project's Universal Render Pipeline/Lit shader is required.");

            List<Face> faces = CreateGeometry();
            float bottom = float.PositiveInfinity;
            foreach (Face face in faces)
                bottom = Mathf.Min(bottom, Mathf.Min(face.a.y, Mathf.Min(face.b.y, face.c.y)));
            Vector3 offset = new Vector3(0, -bottom, 0);
            Mesh generated = CreateMesh(faces, offset);
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if (mesh == null) { AssetDatabase.CreateAsset(generated, MeshPath); mesh = generated; }
            else { EditorUtility.CopySerialized(generated, mesh); UnityEngine.Object.DestroyImmediate(generated); EditorUtility.SetDirty(mesh); }

            WriteAtlas(faces);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 2;
            importer.SaveAndReimport();
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (albedo == null) throw new InvalidOperationException("Albedo texture import failed.");

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, MaterialPath); }
            material.name = "OG_Kush";
            material.shader = shader;
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.08f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);

            root = new GameObject("OG_Kush");
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            CapsuleCollider collider = root.AddComponent<CapsuleCollider>();
            collider.direction = 2;
            collider.center = mesh.bounds.center;
            collider.radius = Mathf.Min(mesh.bounds.extents.x, mesh.bounds.extents.y) * 0.94f;
            collider.height = mesh.bounds.size.z * 0.94f;
            bool saved;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out saved);
            if (!saved || prefab == null) throw new InvalidOperationException("Prefab save failed.");
            AssetDatabase.SaveAssets();

            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            bool valid = loaded != null && loaded.GetComponent<MeshFilter>() != null
                && loaded.GetComponent<MeshFilter>().sharedMesh == mesh
                && loaded.GetComponent<MeshRenderer>().sharedMaterial == material
                && material.GetTexture("_BaseMap") == albedo
                && loaded.GetComponent<CapsuleCollider>().direction == 2;
            if (!valid) throw new InvalidOperationException("Saved prefab dependency validation failed.");
            RenderPreview(mesh, material, result.preview);
            result.success = true;
            result.message = "OG Kush mesh, albedo, material, prefab and preview generated and validated.";
            result.triangles = mesh.triangles.Length / 3;
            result.vertices = mesh.vertexCount;
            result.leafCount = 16;
            result.boundsSize = mesh.bounds.size;
            result.boundsCenter = mesh.bounds.center;
            result.shader = shader.name;
            result.dependenciesValid = true;
            Debug.Log("[OG Kush] " + result.message + " Triangles: " + result.triangles + "; bounds: " + result.boundsSize);
        }
        catch (Exception exception)
        {
            result.message = exception.ToString();
            Debug.LogError("[OG Kush] " + exception);
        }
        finally
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            File.WriteAllText(ResultPath, JsonUtility.ToJson(result, true));
            building = false;
        }
        if (!result.success && Application.isBatchMode)
            throw new InvalidOperationException(result.message);
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string parent = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = parent + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, parts[i]);
            parent = next;
        }
    }

    private static Vector3 Shape(Vector3 unit)
    {
        float lobes = 1f + 0.055f * Mathf.Sin(unit.x * 8f + unit.z * 4f)
            + 0.035f * Mathf.Cos(unit.y * 9f - unit.z * 7f);
        float taper = 1f - 0.10f * unit.z;
        return new Vector3(unit.x * 0.045f * lobes * taper + 0.003f * unit.z * unit.z,
            unit.y * 0.031f * lobes * taper + 0.002f * unit.z,
            unit.z * 0.073f * lobes);
    }

    private static List<Face> CreateGeometry()
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        Vector3[] v = {
            new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
            new Vector3(0,-1,t), new Vector3(0,1,t), new Vector3(0,-1,-t), new Vector3(0,1,-t),
            new Vector3(t,0,-1), new Vector3(t,0,1), new Vector3(-t,0,-1), new Vector3(-t,0,1)
        };
        for (int i = 0; i < v.Length; i++) v[i].Normalize();
        int[] indices = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4,
            11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        var sphere = new List<Face>();
        for (int i = 0; i < indices.Length; i += 3)
            Subdivide(v[indices[i]], v[indices[i + 1]], v[indices[i + 2]], 2, sphere);
        var result = new List<Face>();
        foreach (Face f in sphere)
            Add(result, Shape(f.a), Shape(f.b), Shape(f.c), (f.a + f.b + f.c).normalized, 0);

        // Uneven short folded leaves hug the fruit, breaking only its silhouette.
        for (int i = 0; i < 16; i++)
        {
            float z = Mathf.Lerp(-0.71f, 0.73f, (i + 0.35f) / 16f);
            float angle = i * 2.399963f + 0.25f;
            float ring = Mathf.Sqrt(1f - z * z);
            Vector3 unit = new Vector3(Mathf.Cos(angle) * ring, Mathf.Sin(angle) * ring, z);
            Vector3 normal = new Vector3(unit.x / 0.045f, unit.y / 0.031f, unit.z / 0.073f).normalized;
            Vector3 center = Shape(unit) - normal * 0.0013f;
            Vector3 along = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
            if (i % 5 == 0) along = -along;
            along = Quaternion.AngleAxis(18f * Mathf.Sin(i * 2.1f), normal) * along;
            Vector3 across = Vector3.Cross(normal, along).normalized;
            float length = 0.022f + 0.006f * (0.5f + 0.5f * Mathf.Sin(i * 1.7f));
            float width = 0.008f + 0.003f * (0.5f + 0.5f * Mathf.Cos(i * 2.7f));
            Vector3 basePoint = center - along * length * 0.52f - normal * 0.001f;
            Vector3 left = center - across * width * 0.5f;
            Vector3 right = center + across * width * 0.5f;
            Vector3 tip = center + along * length * 0.63f + normal * (0.004f + 0.002f * Mathf.Sin(i));
            Vector3 ridge = center + normal * 0.0032f;
            Add(result, basePoint, left, ridge, normal, 1);
            Add(result, left, tip, ridge, normal, 1);
            Add(result, tip, right, ridge, normal, 1);
            Add(result, right, basePoint, ridge, normal, 1);
            Add(result, basePoint, tip, left, -normal, 1);
            Add(result, basePoint, right, tip, -normal, 1);
        }

        // Small five-sided stalk, tucked into the narrow end.
        Vector3 start = new Vector3(0.004f, -0.001f, -0.066f);
        Vector3 end = new Vector3(0.007f, 0.001f, -0.088f);
        Vector3 axis = (end - start).normalized;
        Vector3 x = Vector3.Cross(axis, Vector3.up).normalized;
        Vector3 y = Vector3.Cross(axis, x).normalized;
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            float b = (i + 1) * Mathf.PI * 2f / 5f;
            Vector3 na = x * Mathf.Cos(a) + y * Mathf.Sin(a);
            Vector3 nb = x * Mathf.Cos(b) + y * Mathf.Sin(b);
            Vector3 p0 = start + na * 0.0038f, p1 = start + nb * 0.0038f;
            Vector3 p2 = end + na * 0.0024f, p3 = end + nb * 0.0024f;
            Add(result, p0, p1, p2, na + nb, 2);
            Add(result, p1, p3, p2, na + nb, 2);
            Add(result, end, p2, p3, axis, 2);
            Add(result, start, p1, p0, -axis, 2);
        }
        return result;
    }

    private static void Subdivide(Vector3 a, Vector3 b, Vector3 c, int level, List<Face> faces)
    {
        if (level == 0) { faces.Add(new Face(a, b, c, 0)); return; }
        Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
        Subdivide(a, ab, ca, level - 1, faces);
        Subdivide(b, bc, ab, level - 1, faces);
        Subdivide(c, ca, bc, level - 1, faces);
        Subdivide(ab, bc, ca, level - 1, faces);
    }

    private static void Add(List<Face> faces, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int kind)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
        { Vector3 swap = b; b = c; c = swap; }
        faces.Add(new Face(a, b, c, kind));
    }

    private static Mesh CreateMesh(List<Face> faces, Vector3 offset)
    {
        int width = AtlasColumns * TileSize;
        int height = Mathf.NextPowerOfTwo(Mathf.CeilToInt(faces.Count / (float)AtlasColumns) * TileSize);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int i = 0; i < faces.Count; i++)
        {
            Face f = faces[i];
            Vector3 normal = Vector3.Cross(f.b - f.a, f.c - f.a).normalized;
            int first = vertices.Count;
            vertices.Add(f.a + offset); vertices.Add(f.b + offset); vertices.Add(f.c + offset);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
            float x = (i % AtlasColumns) * TileSize, y = (i / AtlasColumns) * TileSize;
            uvs.Add(new Vector2((x + 2.5f) / width, (y + 2.5f) / height));
            uvs.Add(new Vector2((x + 29.5f) / width, (y + 2.5f) / height));
            uvs.Add(new Vector2((x + 2.5f) / width, (y + 29.5f) / height));
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
        }
        var mesh = new Mesh { name = "OG_Kush_Mesh" };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        return mesh;
    }

    private static Color SurfaceColor(Vector3 position, int kind)
    {
        Vector3 p = position * 43f + new Vector3(8.7f, 4.2f, 12.8f);
        float noise = (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 17f, p.z)
            + Mathf.PerlinNoise(p.z + 6f, p.x + 11f)) / 3f;
        float detail = Mathf.PerlinNoise(p.x * 2.2f + p.z, p.y * 2.2f) - 0.5f;
        noise += detail * 0.12f;
        Color color;
        if (noise < 0.405f) color = new Color32(65, 79, 37, 255);
        else if (noise < 0.485f) color = new Color32(84, 101, 44, 255);
        else if (noise < 0.555f) color = new Color32(104, 119, 49, 255);
        else color = new Color32(126, 137, 62, 255);
        if (kind == 1) color = Color.Lerp(color, new Color32(53, 70, 33, 255), 0.30f);
        if (kind == 2) color = Color.Lerp(new Color32(87, 88, 44, 255), new Color32(112, 113, 55, 255), noise);
        return color;
    }

    private static void WriteAtlas(List<Face> faces)
    {
        int width = AtlasColumns * TileSize;
        int height = Mathf.NextPowerOfTwo(Mathf.CeilToInt(faces.Count / (float)AtlasColumns) * TileSize);
        var pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(75, 90, 40, 255);
        for (int i = 0; i < faces.Count; i++)
        {
            Face f = faces[i];
            int ox = (i % AtlasColumns) * TileSize, oy = (i / AtlasColumns) * TileSize;
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                float b = Mathf.Clamp01((x - 2f) / 27f), c = Mathf.Clamp01((y - 2f) / 27f);
                if (b + c > 1f) { float total = b + c; b /= total; c /= total; }
                Vector3 point = f.a * (1f - b - c) + f.b * b + f.c * c;
                pixels[(oy + y) * width + ox + x] = SurfaceColor(point, f.kind);
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
        texture.SetPixels32(pixels); texture.Apply();
        File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
    }

    private static void RenderPreview(Mesh mesh, Material material, string path)
    {
        var preview = new PreviewRenderUtility();
        RenderTexture previous = RenderTexture.active;
        Texture2D image = null;
        RenderTexture copy = null;
        try
        {
            preview.camera.orthographic = true;
            preview.camera.orthographicSize = 0.106f;
            preview.camera.nearClipPlane = 0.01f;
            preview.camera.farClipPlane = 10f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0.105f, 0.12f, 0.135f, 1f);
            preview.camera.transform.position = mesh.bounds.center + new Vector3(1.1f, 0.85f, 1.4f).normalized * 0.5f;
            preview.camera.transform.LookAt(mesh.bounds.center);
            preview.ambientColor = new Color(0.52f, 0.53f, 0.55f);
            preview.lights[0].color = Color.white;
            preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(45f, -35f, 0);
            preview.lights[1].color = new Color(0.85f, 0.90f, 1f);
            preview.lights[1].intensity = 0.7f;
            preview.lights[1].transform.rotation = Quaternion.Euler(30f, 145f, 0);
            preview.BeginPreview(new Rect(0, 0, 1024, 1024), GUIStyle.none);
            preview.DrawMesh(mesh, Matrix4x4.identity, material, 0);
            preview.Render(true, true);
            Texture rendered = preview.EndPreview();
            copy = RenderTexture.GetTemporary(1024, 1024, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rendered, copy);
            RenderTexture.active = copy;
            image = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (copy != null) RenderTexture.ReleaseTemporary(copy);
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            preview.Cleanup();
        }
    }
}
