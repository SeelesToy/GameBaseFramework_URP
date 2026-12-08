using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Deterministic editor-only source for the low-poly wooden round table.</summary>
public static class WoodenRoundTableBuilder
{
    private const string Root = "Assets/GameMain/Res/Prefabs/Furniture/Wooden Round Table";
    private const string MeshPath = Root + "/Models/Wooden_Round_Table_Mesh.asset";
    private const string ColliderPath = Root + "/Models/Wooden_Round_Table_Collider.asset";
    private const string MaterialPath = Root + "/Materials/Wooden_Round_Table.mat";
    private const string TexturePath = Root + "/Textures/Wooden_Round_Table_Albedo.png";
    private const string PrefabPath = Root + "/Wooden_Round_Table.prefab";
    private const int Tile = 64;
    private const int Columns = 32;
    private const float Radius = 0.39f;
    private const float Height = 0.66f;
    private static readonly float[] BoardTints = { 0.97f, 1.045f, 0.92f, 1.02f, 1.065f, 0.955f, 1f };

    private struct Face
    {
        public Vector3 a, b, c, grain, across;
        public int seed, kind;
        public Face(Vector3 a, Vector3 b, Vector3 c, Vector3 grain, Vector3 across, int seed, int kind)
        { this.a = a; this.b = b; this.c = c; this.grain = grain; this.across = across; this.seed = seed; this.kind = kind; }
    }

    [Serializable]
    private class Result
    {
        public bool success, dependenciesValid;
        public string message, shader, prefab, preview;
        public int triangles, vertices, boards, legs, colliders;
        public Vector3 boundsSize, boundsCenter;
    }

    [MenuItem("Tools/Art/Wooden Round Table/Rebuild Model")]
    public static void Build()
    {
        var result = new Result { prefab = PrefabPath, preview = "Library/WoodenRoundTablePreview.png" };
        GameObject root = null;
        try
        {
            EnsureFolder(Root + "/Models"); EnsureFolder(Root + "/Materials"); EnsureFolder(Root + "/Textures");
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Universal Render Pipeline/Lit is required.");
            List<Face> faces = Geometry();
            Mesh mesh = SaveMesh(CreateMesh(faces, "Wooden_Round_Table_Mesh"), MeshPath);
            Mesh collisionMesh = SaveMesh(CreateTopCollider(), ColliderPath);
            WriteAtlas(faces);
            AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true; importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true; importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp; importer.anisoLevel = 2;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048; importer.SaveAndReimport();
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, MaterialPath); }
            material.name = "Wooden_Round_Table"; material.shader = shader;
            material.SetTexture("_BaseMap", texture); material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0f); material.SetFloat("_Smoothness", 0.06f);
            material.SetFloat("_SpecularHighlights", 0f); material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            EditorUtility.SetDirty(material);

            root = new GameObject("Wooden_Round_Table");
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = root.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On; renderer.receiveShadows = true;
            MeshCollider topCollider = root.AddComponent<MeshCollider>();
            topCollider.sharedMesh = collisionMesh; topCollider.convex = true;
            int legIndex = 0;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                // A rotated box follows each leg's real axis; top and feet remain inside its volume.
                Vector3 foot = new Vector3(sx * 0.268f, 0.004f, sz * 0.268f);
                Vector3 shoulder = new Vector3(sx * 0.209f, 0.606f, sz * 0.209f);
                GameObject child = new GameObject("Leg_Collider_" + (++legIndex));
                child.transform.SetParent(root.transform, false);
                child.transform.localPosition = (foot + shoulder) * 0.5f;
                child.transform.localRotation = Quaternion.FromToRotation(Vector3.up, shoulder - foot);
                child.AddComponent<BoxCollider>().size = new Vector3(0.062f, (shoulder - foot).magnitude, 0.062f);
            }
            bool saved;
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out saved);
            AssetDatabase.SaveAssets();
            if (!saved || prefab == null) throw new InvalidOperationException("Prefab save failed.");
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            bool valid = prefab != null && prefab.GetComponent<MeshFilter>().sharedMesh == mesh
                && prefab.GetComponent<MeshRenderer>().sharedMaterial == material
                && material.GetTexture("_BaseMap") == texture && texture != null
                && prefab.GetComponent<MeshCollider>().sharedMesh == collisionMesh
                && prefab.GetComponentsInChildren<Collider>().Length == 5
                && prefab.GetComponentsInChildren<MeshRenderer>().Length == 1;
            if (!valid) throw new InvalidOperationException("Saved dependencies or collider count did not validate.");
            if (Mathf.Abs(mesh.bounds.min.y) > 0.00001f || faces.Count >= 1500)
                throw new InvalidOperationException("Unexpected pivot or triangle budget.");
            RenderPreview(mesh, material, result.preview);
            result.success = true; result.dependenciesValid = true;
            result.message = "Round table mesh, wood atlas, material, convex tabletop and four leg colliders validated.";
            result.triangles = faces.Count; result.vertices = mesh.vertexCount;
            result.boards = 7; result.legs = 4; result.colliders = 5;
            result.boundsSize = mesh.bounds.size; result.boundsCenter = mesh.bounds.center;
            result.shader = shader.name;
            Debug.Log("[Wooden Round Table] " + result.message + " Triangles: " + result.triangles);
        }
        catch (Exception exception) { result.message = exception.ToString(); Debug.LogError(exception); }
        finally
        {
            if (root != null) UnityEngine.Object.DestroyImmediate(root);
            File.WriteAllText("Library/WoodenRoundTableBuild.result", JsonUtility.ToJson(result, true));
        }
        if (!result.success && Application.isBatchMode) throw new InvalidOperationException(result.message);
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/'); string parent = parts[0];
        for (int i = 1; i < parts.Length; i++)
        { string next = parent + "/" + parts[i]; if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, parts[i]); parent = next; }
    }

    private static Mesh SaveMesh(Mesh generated, string path)
    {
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(generated, path); return generated; }
        EditorUtility.CopySerialized(generated, old); EditorUtility.SetDirty(old);
        UnityEngine.Object.DestroyImmediate(generated); return old;
    }

    private static List<Face> Geometry()
    {
        var faces = new List<Face>();
        var circle = new List<Vector2>();
        for (int i = 0; i < 24; i++)
        { float a = i * Mathf.PI * 2f / 24; circle.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Radius); }
        float width = Radius * 2f / 7f;
        for (int board = 0; board < 7; board++)
        {
            float left = -Radius + board * width + (board == 0 ? 0 : 0.0009f);
            float right = -Radius + (board + 1) * width - (board == 6 ? 0 : 0.0009f);
            List<Vector2> outline = Clean(Clip(Clip(circle, left, true), right, false));
            List<Vector2> inset = Inset(outline, 0.0022f);
            Vector3[] bottom = Ring(inset, Height - 0.055f);
            Vector3[] lower = Ring(outline, Height - 0.052f);
            Vector3[] upper = Ring(outline, Height - 0.004f);
            Vector3[] top = Ring(inset, Height);
            Cap(faces, bottom, Vector3.down, Vector3.forward, Vector3.right, board, 0);
            Cap(faces, top, Vector3.up, Vector3.forward, Vector3.right, board, 0);
            Join(faces, bottom, lower, Vector3.forward, Vector3.right, board, 0);
            Join(faces, lower, upper, Vector3.forward, Vector3.right, board, 0);
            Join(faces, upper, top, Vector3.forward, Vector3.right, board, 0);
        }
        int seed = 10;
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
        {
            Vector3 foot = new Vector3(sx * 0.268f, 0, sz * 0.268f);
            Vector3 shoulder = new Vector3(sx * 0.209f, 0.610f, sz * 0.209f);
            Vector3 axis = (shoulder - foot).normalized;
            Vector3[] low = Profile(foot, Vector3.right, Vector3.forward, 0.043f, 0.043f, 0.004f);
            Vector3[] high = Profile(shoulder, Vector3.right, Vector3.forward, 0.066f, 0.066f, 0.0055f);
            Cap(faces, low, -axis, axis, new Vector3(0.7f, 0, 0.7f), seed, 1);
            Cap(faces, high, axis, axis, new Vector3(0.7f, 0, 0.7f), seed, 1);
            Join(faces, low, high, axis, new Vector3(0.7f, 0, 0.7f), seed++, 1);
        }
        // Four deep apron rails meet the shoulders and the underside of the top.
        for (int side = -1; side <= 1; side += 2)
        {
            Beam(faces, new Vector3(-0.218f, 0.563f, side * 0.213f), new Vector3(0.218f, 0.563f, side * 0.213f), 0.035f, 0.080f, 0.003f, seed++);
            Beam(faces, new Vector3(side * 0.213f, 0.563f, -0.218f), new Vector3(side * 0.213f, 0.563f, 0.218f), 0.035f, 0.080f, 0.003f, seed++);
        }
        // Modest H-shaped stretchers brace the four legs without filling the open space.
        for (int side = -1; side <= 1; side += 2)
            Beam(faces, new Vector3(side * 0.247f, 0.218f, -0.249f), new Vector3(side * 0.247f, 0.218f, 0.249f), 0.029f, 0.040f, 0.0025f, seed++);
        Beam(faces, new Vector3(-0.249f, 0.218f, 0), new Vector3(0.249f, 0.218f, 0), 0.030f, 0.040f, 0.0025f, seed++);
        return faces;
    }

    private static List<Vector2> Clip(List<Vector2> polygon, float x, bool keepGreater)
    {
        var result = new List<Vector2>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            bool ain = keepGreater ? a.x >= x : a.x <= x;
            bool bin = keepGreater ? b.x >= x : b.x <= x;
            if (ain) result.Add(a);
            if (ain != bin) result.Add(Vector2.Lerp(a, b, (x - a.x) / (b.x - a.x)));
        }
        return result;
    }

    private static List<Vector2> Clean(List<Vector2> polygon)
    {
        var result = new List<Vector2>();
        foreach (Vector2 p in polygon)
            if (result.Count == 0 || (result[result.Count - 1] - p).sqrMagnitude > 1e-12f) result.Add(p);
        if (result.Count > 1 && (result[0] - result[result.Count - 1]).sqrMagnitude < 1e-12f) result.RemoveAt(result.Count - 1);
        bool changed = true;
        while (changed && result.Count > 3)
        {
            changed = false;
            for (int i = 0; i < result.Count; i++)
            {
                Vector2 a = result[i] - result[(i + result.Count - 1) % result.Count];
                Vector2 b = result[(i + 1) % result.Count] - result[i];
                if (Mathf.Abs(a.x * b.y - a.y * b.x) < 1e-9f)
                { result.RemoveAt(i); changed = true; break; }
            }
        }
        return result;
    }

    private static List<Vector2> Inset(List<Vector2> polygon, float amount)
    {
        var result = new List<Vector2>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Vector2 before = (polygon[i] - polygon[(i + polygon.Count - 1) % polygon.Count]).normalized;
            Vector2 after = (polygon[(i + 1) % polygon.Count] - polygon[i]).normalized;
            Vector2 n0 = new Vector2(-before.y, before.x), n1 = new Vector2(-after.y, after.x);
            Vector2 bisector = (n0 + n1).normalized;
            result.Add(polygon[i] + bisector * (amount / Mathf.Max(0.2f, Vector2.Dot(bisector, n0))));
        }
        return result;
    }

    private static Vector3[] Ring(List<Vector2> points, float y)
    { var result = new Vector3[points.Count]; for (int i = 0; i < points.Count; i++) result[i] = new Vector3(points[i].x, y, points[i].y); return result; }

    private static Vector3[] Profile(Vector3 center, Vector3 u, Vector3 v, float width, float height, float bevel)
    {
        float x = width * 0.5f, y = height * 0.5f;
        Vector2[] p = { new Vector2(-x + bevel,-y), new Vector2(x - bevel,-y), new Vector2(x,-y + bevel), new Vector2(x,y - bevel),
            new Vector2(x - bevel,y), new Vector2(-x + bevel,y), new Vector2(-x,y - bevel), new Vector2(-x,-y + bevel) };
        var result = new Vector3[p.Length];
        for (int i = 0; i < p.Length; i++) result[i] = center + u * p[i].x + v * p[i].y;
        return result;
    }

    private static void Beam(List<Face> faces, Vector3 a, Vector3 b, float width, float height, float bevel, int seed)
    {
        Vector3 axis = (b - a).normalized, side = Vector3.Cross(Vector3.up, axis).normalized;
        Vector3[] start = Profile(a, side, Vector3.up, width, height, bevel);
        Vector3[] end = Profile(b, side, Vector3.up, width, height, bevel);
        Cap(faces, start, -axis, axis, Vector3.up, seed, 2);
        Cap(faces, end, axis, axis, Vector3.up, seed, 2);
        Join(faces, start, end, axis, Vector3.up, seed, 2);
    }

    private static void Cap(List<Face> faces, Vector3[] ring, Vector3 normal, Vector3 grain, Vector3 across, int seed, int kind)
    { for (int i = 1; i < ring.Length - 1; i++) Add(faces, ring[0], ring[i], ring[i + 1], normal, grain, across, seed, kind); }

    private static void Join(List<Face> faces, Vector3[] a, Vector3[] b, Vector3 grain, Vector3 across, int seed, int kind)
    {
        Vector3 ca = Vector3.zero, cb = Vector3.zero;
        for (int i = 0; i < a.Length; i++) { ca += a[i]; cb += b[i]; }
        ca /= a.Length; cb /= b.Length;
        for (int i = 0; i < a.Length; i++)
        {
            int j = (i + 1) % a.Length;
            Vector3 outward = (a[i] + a[j] + b[i] + b[j]) * 0.25f - (ca + cb) * 0.5f;
            Add(faces, a[i], a[j], b[j], outward, grain, across, seed, kind);
            Add(faces, a[i], b[j], b[i], outward, grain, across, seed, kind);
        }
    }

    private static void Add(List<Face> faces, Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Vector3 grain, Vector3 across, int seed, int kind)
    {
        Vector3 cross = Vector3.Cross(b - a, c - a);
        if (cross.sqrMagnitude < 1e-14f) return;
        if (Vector3.Dot(cross, outward) < 0) { Vector3 swap = b; b = c; c = swap; }
        faces.Add(new Face(a, b, c, grain, across, seed, kind));
    }

    private static Mesh CreateMesh(List<Face> faces, string name)
    {
        int width = Columns * Tile, height = Mathf.NextPowerOfTwo(Mathf.CeilToInt(faces.Count / (float)Columns) * Tile);
        var vertices = new List<Vector3>(); var normals = new List<Vector3>();
        var uv = new List<Vector2>(); var indices = new List<int>();
        for (int i = 0; i < faces.Count; i++)
        {
            Face f = faces[i]; Vector3 n = Vector3.Cross(f.b - f.a, f.c - f.a).normalized;
            int first = vertices.Count; vertices.Add(f.a); vertices.Add(f.b); vertices.Add(f.c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            float x = (i % Columns) * Tile, y = (i / Columns) * Tile;
            uv.Add(new Vector2((x + 3.5f) / width, (y + 3.5f) / height));
            uv.Add(new Vector2((x + Tile - 3.5f) / width, (y + 3.5f) / height));
            uv.Add(new Vector2((x + 3.5f) / width, (y + Tile - 3.5f) / height));
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uv); mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds(); mesh.RecalculateTangents(); return mesh;
    }

    private static Mesh CreateTopCollider()
    {
        var v = new List<Vector3>(); var t = new List<int>();
        for (int layer = 0; layer < 2; layer++)
        for (int i = 0; i < 16; i++)
        { float a = i * Mathf.PI * 2f / 16f; v.Add(new Vector3(Mathf.Cos(a) * Radius, Height - (1 - layer) * 0.055f, Mathf.Sin(a) * Radius)); }
        for (int i = 1; i < 15; i++) { t.Add(0); t.Add(i); t.Add(i + 1); t.Add(16); t.Add(16 + i + 1); t.Add(16 + i); }
        for (int i = 0; i < 16; i++) { int j = (i + 1) % 16; t.Add(i); t.Add(16 + i); t.Add(16 + j); t.Add(i); t.Add(16 + j); t.Add(j); }
        var mesh = new Mesh { name = "Wooden_Round_Table_Collider" };
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
    }

    private static Color Wood(Vector3 p, Face face)
    {
        float length = Vector3.Dot(p, face.grain), across = Vector3.Dot(p, face.across);
        float phase = face.seed * 2.138f;
        float flow = Mathf.Sin(length * 6.5f + phase) * 1.25f + Mathf.Sin(length * 14f + phase) * 0.20f;
        float line = Mathf.Sin(across * 145f + flow + phase);
        float broad = Mathf.PerlinNoise(across * 18f + phase + 30f, length * 4f + 19f);
        float stroke = Mathf.PerlinNoise(across * 9f + phase + 12f, length * 7f + 30f);
        float shade = line < -0.94f && stroke > 0.39f ? 0.85f : line < -0.80f && stroke > 0.35f ? 0.94f : line > 0.55f ? 1.025f : 1f;
        shade *= broad < 0.38f ? 0.96f : broad > 0.62f ? 1.035f : 1f;
        if (face.kind == 0)
        {
            shade *= BoardTints[face.seed % 7];
            // Two small, deliberately graphic knots rather than photographic speckle.
            if (face.seed == 1 || face.seed == 4)
            {
                float centerX = -Radius + (face.seed + 0.5f) * (Radius * 2f / 7f) + 0.014f;
                float centerZ = face.seed == 1 ? -0.115f : 0.135f;
                float dx = (p.x - centerX) / 0.0075f, dz = (p.z - centerZ) / 0.017f;
                float distance = Mathf.Sqrt(dx * dx + dz * dz);
                if (distance < 0.48f) shade *= 0.61f;
                else if (distance < 0.72f || (distance > 1.05f && distance < 1.22f)) shade *= 0.81f;
            }
        }
        else shade *= face.kind == 1 ? 0.89f + 0.035f * (face.seed % 3) : 0.91f;
        Color color = new Color32(158, 112, 72, 255);
        return new Color(Mathf.Clamp01(color.r * shade), Mathf.Clamp01(color.g * shade), Mathf.Clamp01(color.b * shade), 1);
    }

    private static void WriteAtlas(List<Face> faces)
    {
        int width = Columns * Tile, height = Mathf.NextPowerOfTwo(Mathf.CeilToInt(faces.Count / (float)Columns) * Tile);
        var pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(145, 96, 55, 255);
        for (int i = 0; i < faces.Count; i++)
        {
            Face f = faces[i]; int ox = (i % Columns) * Tile, oy = (i / Columns) * Tile;
            for (int y = 0; y < Tile; y++)
            for (int x = 0; x < Tile; x++)
            {
                float b = Mathf.Clamp01((x - 3f) / (Tile - 7f)), c = Mathf.Clamp01((y - 3f) / (Tile - 7f));
                if (b + c > 1f) { float sum = b + c; b /= sum; c /= sum; }
                pixels[(oy + y) * width + ox + x] = Wood(f.a * (1f - b - c) + f.b * b + f.c * c, f);
            }
        }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
        texture.SetPixels32(pixels); texture.Apply(); File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
    }

    private static void RenderPreview(Mesh mesh, Material material, string path)
    {
        var preview = new PreviewRenderUtility(); RenderTexture previous = RenderTexture.active;
        Texture2D image = null; RenderTexture copy = null;
        try
        {
            preview.camera.orthographic = true; preview.camera.orthographicSize = 0.57f;
            preview.camera.nearClipPlane = 0.01f; preview.camera.farClipPlane = 10f;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(0.105f, 0.12f, 0.135f, 1f);
            Vector3 target = mesh.bounds.center + new Vector3(0, 0.03f, 0);
            preview.camera.transform.position = target + new Vector3(1.15f, 0.9f, 1.5f).normalized * 2.5f;
            preview.camera.transform.LookAt(target);
            preview.ambientColor = new Color(0.52f, 0.52f, 0.53f);
            preview.lights[0].color = new Color(1f, 0.97f, 0.92f); preview.lights[0].intensity = 1.2f;
            preview.lights[0].transform.rotation = Quaternion.Euler(45, -35, 0);
            preview.lights[1].color = new Color(0.90f, 0.94f, 1f); preview.lights[1].intensity = 0.65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(30, 145, 0);
            preview.BeginPreview(new Rect(0, 0, 1024, 1024), GUIStyle.none);
            preview.DrawMesh(mesh, Matrix4x4.identity, material, 0); preview.Render(true, true);
            Texture rendered = preview.EndPreview();
            copy = RenderTexture.GetTemporary(1024, 1024, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(rendered, copy); RenderTexture.active = copy;
            image = new Texture2D(1024, 1024, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous; if (copy != null) RenderTexture.ReleaseTemporary(copy);
            if (image != null) UnityEngine.Object.DestroyImmediate(image); preview.Cleanup();
        }
    }
}

