#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Spine;
using Spine.Unity;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Synchronizes generated source references while preserving prefab and material edits.</summary>
[InitializeOnLoad]
public static class LittleRedHoodAssetBuilder {
    public const string Root = "Assets/GameMain/Res/Character/LittleRedHood";
    const string AtlasPath = Root + "/LittleRedHood_UnityAtlas.asset";
    const string DataPath = Root + "/LittleRedHood_UnitySkeletonData.asset";
    const string PrefabPath = Root + "/LittleRedHood.prefab";
    const string BuilderVersion = "3-pixel";
    static bool building;

    static LittleRedHoodAssetBuilder() { Schedule(); }
    internal static void Schedule() {
        EditorApplication.delayCall -= BuildWhenReady;
        EditorApplication.delayCall += BuildWhenReady;
    }
    static void BuildWhenReady() {
        if (building || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Schedule(); return; }
        if (AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/LittleRedHood.json") == null ||
            AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/LittleRedHood.atlas.txt") == null) return;
        try {
            var source = ReadSourceState();
            string reportPath = Path.Combine(ValidationDirectory, "unity-import-report.json");
            if (File.Exists(reportPath)) {
                var report = JsonUtility.FromJson<ImportReport>(File.ReadAllText(reportPath));
                if (report != null && report.passed && report.sourceStamp == source.stamp &&
                    GeneratedAssetsPresent(source.textures.Count)) return;
            }
            BuildAssets();
        }
        catch (Exception ex) { Debug.LogWarning("LittleRedHood automatic import deferred: " + ex.Message); }
    }

    [MenuItem("Tools/Little Red Hood/Create or validate Spine assets")]
    public static void BuildAssets() {
        if (building) return;
        building = true;
        try {
            var json = Required<TextAsset>(Root + "/LittleRedHood.json");
            var atlasText = Required<TextAsset>(Root + "/LittleRedHood.atlas.txt");
            var source = ReadSourceState();
            var atlas = AssetDatabase.LoadAssetAtPath<SpineAtlasAsset>(AtlasPath);
            var textures = new PageTextures();
            Atlas parsed;
            using (var reader = new StringReader(atlasText.text)) parsed = new Atlas(reader, Root, textures);
            var shader = Shader.Find("Universal Render Pipeline/Spine/Skeleton");
            if (shader == null) throw new InvalidOperationException("Project Spine URP shader is missing.");
            var materials = new List<Material>();
            foreach (var page in parsed.Pages) {
                string texturePath = Root + "/" + page.name;
                ConfigureTexture(texturePath);
                var texture = Required<Texture2D>(texturePath);
                string materialPath = Root + "/" + Path.GetFileNameWithoutExtension(page.name) + "_URP.mat";
                // Preserve a deliberately assigned material for this same texture page.
                Material material = null;
                if (atlas != null && atlas.materials != null)
                    foreach (var candidate in atlas.materials)
                        if (candidate != null && candidate.mainTexture == texture) { material = candidate; break; }
                if (material == null) material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null) {
                    GuardNewPath(materialPath);
                    material = new Material(shader) { name = Path.GetFileNameWithoutExtension(materialPath), mainTexture = texture };
                    material.SetFloat("_StraightAlphaInput", 1);
                    material.EnableKeyword("_STRAIGHT_ALPHA_INPUT");
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                materials.Add(material);
            }
            parsed.Dispose();
            if (atlas == null) {
                GuardNewPath(AtlasPath);
                atlas = SpineAtlasAsset.CreateRuntimeInstance(atlasText, materials.ToArray(), true);
                atlas.name = "LittleRedHood_UnityAtlas";
                AssetDatabase.CreateAsset(atlas, AtlasPath);
            } else {
                bool changed = atlas.atlasFile != atlasText || !SameMaterials(atlas.materials, materials);
                atlas.atlasFile = atlasText;
                atlas.materials = materials.ToArray();
                atlas.Clear();
                if (changed) EditorUtility.SetDirty(atlas);
            }
            var data = AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(DataPath);
            if (data == null) {
                GuardNewPath(DataPath);
                data = SkeletonDataAsset.CreateRuntimeInstance(json, atlas, true, 0.01f);
                data.name = "LittleRedHood_UnitySkeletonData";
                data.defaultMix = 0.12f;
                AssetDatabase.CreateAsset(data, DataPath);
            } else {
                bool changed = data.skeletonJSON != json;
                data.skeletonJSON = json;
                var dataAtlases = new List<AtlasAssetBase>(data.atlasAssets ?? new AtlasAssetBase[0]);
                if (!dataAtlases.Contains(atlas)) { dataAtlases.Add(atlas); changed = true; }
                data.atlasAssets = dataAtlases.ToArray();
                // Preserve scale, mixing tables, modifiers and controller on the existing asset.
                data.Clear();
                if (changed) EditorUtility.SetDirty(data);
            }
            if (data.GetSkeletonData(false) == null) throw new InvalidOperationException("Spine could not load LittleRedHood skeleton data.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) {
                GuardNewPath(PrefabPath);
                var components = SkeletonAnimation.NewSkeletonAnimationGameObject(data);
                var instance = components.skeletonRenderer.gameObject;
                try {
                    instance.name = "LittleRedHood";
                    components.skeletonAnimation.loop = true;
                    components.skeletonAnimation.AnimationName = "idle";
                    components.skeletonAnimation.Update(0);
                    components.skeletonRenderer.LateUpdate();
                    PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                } finally { Object.DestroyImmediate(instance); }
            }
            AssetDatabase.SaveAssets();
            Validate(data, materials, source);
            Debug.Log("LittleRedHood Spine assets ready: " + PrefabPath);
        } finally { building = false; }
    }

    static bool SameMaterials(Material[] existing, List<Material> requested) {
        if (existing == null || existing.Length != requested.Count) return false;
        for (int i = 0; i < existing.Length; i++) if (existing[i] != requested[i]) return false;
        return true;
    }
    static bool GeneratedAssetsPresent(int pages) {
        var atlas = AssetDatabase.LoadAssetAtPath<SpineAtlasAsset>(AtlasPath);
        if (atlas == null || atlas.materials == null || atlas.materials.Length != pages ||
            AssetDatabase.LoadAssetAtPath<SkeletonDataAsset>(DataPath) == null ||
            AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) return false;
        foreach (var material in atlas.materials) {
            if (material == null || material.mainTexture == null || material.mainTexture.filterMode != FilterMode.Point) return false;
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(material.mainTexture)) as TextureImporter;
            if (importer == null || !importer.sRGBTexture) return false;
        }
        return true;
    }

    [Serializable] sealed class TextureSource {
        public string file;
        public string sha256;
    }
    sealed class SourceState {
        public string stamp;
        public string skeletonSha256;
        public string atlasSha256;
        public List<TextureSource> textures = new List<TextureSource>();
    }
    static string HashFile(string path) {
        using (var hash = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    static SourceState ReadSourceState() {
        var result = new SourceState {
            skeletonSha256 = HashFile(Root + "/LittleRedHood.json"),
            atlasSha256 = HashFile(Root + "/LittleRedHood.atlas.txt")
        };
        var stamp = new StringBuilder(BuilderVersion + ":" + result.skeletonSha256 + ":" + result.atlasSha256);
        using (var reader = new StringReader(File.ReadAllText(Root + "/LittleRedHood.atlas.txt"))) {
            var atlas = new Atlas(reader, Root, new SourceTextureLoader());
            try {
                foreach (var page in atlas.Pages) {
                    var texture = new TextureSource { file = page.name, sha256 = HashFile(Root + "/" + page.name) };
                    result.textures.Add(texture);
                    stamp.Append(':').Append(texture.file).Append(':').Append(texture.sha256);
                }
            } finally { atlas.Dispose(); }
        }
        using (var hash = SHA256.Create())
            result.stamp = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(stamp.ToString()))).Replace("-", "").ToLowerInvariant();
        return result;
    }
    sealed class SourceTextureLoader : TextureLoader {
        public void Load(AtlasPage page, string path) { }
        public void Unload(object texture) { }
    }

    static void ConfigureTexture(string path) {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("Texture not imported yet: " + path);
        if (!importer.mipmapEnabled && importer.sRGBTexture && importer.alphaIsTransparency && importer.npotScale == TextureImporterNPOTScale.None &&
            importer.textureCompression == TextureImporterCompression.Uncompressed && importer.wrapMode == TextureWrapMode.Clamp &&
            importer.filterMode == FilterMode.Point && importer.maxTextureSize >= 2048 && importer.textureType == TextureImporterType.Default) return;
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        // These generated palette PNGs use straight alpha and sRGB colors, not PMA data.
        importer.sRGBTexture = true;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Point;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
    }
    static T Required<T>(string path) where T : Object {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("Asset is not ready: " + path);
        return asset;
    }
    static void GuardNewPath(string path) {
        if (File.Exists(path)) throw new IOException("Refusing to replace existing asset: " + path);
    }
    sealed class PageTextures : TextureLoader {
        public void Load(AtlasPage page, string path) {
            var texture = Required<Texture2D>(path.Replace('\\', '/'));
            if (texture.width <= 0 || texture.height <= 0) throw new IOException("Empty atlas texture: " + path);
            page.rendererObject = texture;
        }
        public void Unload(object texture) { }
    }
    [Serializable] sealed class ImportReport {
        public bool passed;
        public string generatedUtc;
        public string unityVersion;
        public string skeletonVersion;
        public string builderVersion;
        public string sourceStamp;
        public string skeletonSha256;
        public string atlasSha256;
        public List<TextureSource> textures;
        public int bones;
        public int slots;
        public int materialPages;
        public int sampledFrames;
        public string textureFiltering = "Point / nearest neighbour; sRGB straight alpha; no mipmaps or compression";
        public List<string> animations = new List<string>();
        public string prefab;
    }
    static string ValidationDirectory {
        get { return Path.GetFullPath(Path.Combine(Application.dataPath, "../../Tools/LittleRedHood/Validation")); }
    }
    static void Validate(SkeletonDataAsset asset, List<Material> materials, SourceState source) {
        var data = asset.GetSkeletonData(false);
        var report = new ImportReport {
            generatedUtc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion,
            skeletonVersion = data.Version, bones = data.Bones.Count, slots = data.Slots.Count,
            materialPages = materials.Count, prefab = PrefabPath,
            builderVersion = BuilderVersion, sourceStamp = source.stamp,
            skeletonSha256 = source.skeletonSha256, atlasSha256 = source.atlasSha256, textures = source.textures
        };
        var skeleton = new Skeleton(data);
        float[] vertices = null;
        foreach (var animation in data.Animations) {
            report.animations.Add(animation.Name);
            for (int frame = 0; frame <= Mathf.CeilToInt(animation.Duration * 60); frame++) {
                skeleton.SetupPose();
                animation.Apply(skeleton, -1, Mathf.Min(frame / 60f, animation.Duration), false, null, 1,
                    MixFrom.Setup, false, false, false);
                skeleton.UpdateWorldTransform(Spine.Physics.None);
                float x, y, width, height;
                skeleton.GetBounds(out x, out y, out width, out height, ref vertices);
                if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y) ||
                    float.IsNaN(width) || float.IsInfinity(width) || width <= 0 ||
                    float.IsNaN(height) || float.IsInfinity(height) || height <= 0)
                    throw new InvalidDataException("Invalid bounds in " + animation.Name + " frame " + frame);
                report.sampledFrames++;
            }
        }
        foreach (var material in materials)
            if (material == null || material.mainTexture == null || material.shader == null || material.shader.name != "Universal Render Pipeline/Spine/Skeleton" || material.mainTexture.filterMode != FilterMode.Point)
                throw new InvalidDataException("Missing or incorrect URP material/texture.");
        report.passed = true;
        Directory.CreateDirectory(ValidationDirectory);
        File.WriteAllText(Path.Combine(ValidationDirectory, "unity-import-report.json"), JsonUtility.ToJson(report, true));
    }

    [MenuItem("Tools/Little Red Hood/Render action previews")]
    public static void RenderActionPreviews() {
        BuildAssets();
        var asset = Required<SkeletonDataAsset>(DataPath);
        var data = asset.GetSkeletonData(false);
        string output = Path.Combine(ValidationDirectory, "UnityPreviews");
        Directory.CreateDirectory(output);
        var utility = new PreviewRenderUtility(true);
        try {
            var components = SkeletonAnimation.NewSkeletonAnimationGameObject(asset);
            var instance = components.skeletonRenderer.gameObject;
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.layer = 30;
            utility.AddSingleGO(instance);
            var camera = utility.camera;
            camera.orthographic = true;
            camera.cullingMask = 1 << 30;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.17f, 1);
            foreach (var animation in data.Animations) {
                for (int sample = 0; sample < 5; sample++) {
                    var entry = components.skeletonAnimation.AnimationState.SetAnimation(0, animation.Name, false);
                    entry.TrackTime = animation.Duration * sample / 4f;
                    components.skeletonAnimation.Update(0);
                    components.skeletonRenderer.LateUpdate();
                    // Fixed 80 x 70 native-pixel camera: one pixel is 8 Spine units.
                    // Fixed framing preserves ground contact and action displacement.
                    camera.transform.position = new Vector3(64 * asset.scale, 216 * asset.scale, -10);
                    camera.transform.rotation = Quaternion.identity;
                    camera.orthographicSize = 280 * asset.scale;
                    utility.BeginStaticPreview(new Rect(0, 0, 80, 70));
                    camera.Render();
                    var texture = utility.EndStaticPreview();
                    try {
                        var nativePixels = texture.GetPixels32();
                        const int zoom = 8;
                        var expanded = new Texture2D(texture.width * zoom, texture.height * zoom, TextureFormat.RGBA32, false);
                        try {
                            expanded.filterMode = FilterMode.Point;
                            var pixels = new Color32[expanded.width * expanded.height];
                            for (int y = 0; y < expanded.height; y++)
                                for (int x = 0; x < expanded.width; x++)
                                    pixels[y * expanded.width + x] = nativePixels[(y / zoom) * texture.width + x / zoom];
                            expanded.SetPixels32(pixels);
                            expanded.Apply(false, false);
                            File.WriteAllBytes(Path.Combine(output, animation.Name + "-" + sample + ".png"), expanded.EncodeToPNG());
                        } finally { Object.DestroyImmediate(expanded); }
                    }
                    finally { Object.DestroyImmediate(texture); }
                }
            }
        } finally { utility.Cleanup(); }
        Debug.Log("LittleRedHood action previews written to " + output);
    }
}

sealed class LittleRedHoodAssetPostprocessor : AssetPostprocessor {
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) {
        foreach (string path in imported)
            if (path.StartsWith(LittleRedHoodAssetBuilder.Root + "/", StringComparison.Ordinal)) {
                LittleRedHoodAssetBuilder.Schedule();
                return;
            }
    }
}
#endif
