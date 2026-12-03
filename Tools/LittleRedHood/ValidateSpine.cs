using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Spine;

// Compiled with the repository's unmodified spine-csharp sources by validate.ps1.
// No substitute JSON parser or animation evaluator is used.
namespace LittleRedHoodValidation {
    public sealed class Report {
        public bool passed;
        public string skeletonVersion;
        public string generatedUtc;
        public string skeletonSha256;
        public string atlasSha256;
        public int sampleRate = 60;
        public int boneCount;
        public int slotCount;
        public int regionCount;
        public int sampledFrames;
        public List<TextureReport> textures = new List<TextureReport>();
        public List<AnimationReport> animations = new List<AnimationReport>();
        public List<string> errors = new List<string>();
        public string limitation = "Validates Spine loading, texture references, finite transforms, bounds and event dispatch. Artistic motion quality requires visual review.";
    }
    public sealed class TextureReport {
        public string name;
        public string sha256;
        public int width;
        public int height;
        public bool hasAlphaChannel;
    }
    public sealed class EventReport {
        public string name;
        public float time;
        public int integer;
        public string text;
    }
    public sealed class AnimationReport {
        public string name;
        public float duration;
        public int frames;
        public int timelineCount;
        public float[] bounds;
        public float maximumBoneDisplacement;
        public List<EventReport> events = new List<EventReport>();
    }
    public sealed class PoseExport {
        public string units = "Spine pixels (Scale=1); matrix=[a,b,c,d,worldX,worldY]; x'=a*x+b*y+worldX; y'=c*x+d*y+worldY";
        public int sampleRate = 60;
        public List<string> boneNames = new List<string>();
        public List<AnimationPoses> animations = new List<AnimationPoses>();
    }
    public sealed class AnimationPoses {
        public string name;
        public float duration;
        public List<PoseFrame> frames = new List<PoseFrame>();
    }
    public sealed class PoseFrame {
        public float time;
        public float[][] bones;
        public List<SlotFrame> slots = new List<SlotFrame>();
    }
    public sealed class SlotFrame {
        public string name;
        public string path;
        public string blend;
        public float[] color;
        public float[] vertices;
        public float[] uvs;
    }
    public sealed class PngMetadataLoader : TextureLoader {
        private readonly Report report;
        public PngMetadataLoader(Report report) { this.report = report; }
        public void Load(AtlasPage page, string path) {
            byte[] bytes = File.ReadAllBytes(path);
            byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (bytes.Length < 33) throw new InvalidDataException("Truncated PNG: " + path);
            for (int i = 0; i < signature.Length; i++)
                if (bytes[i] != signature[i]) throw new InvalidDataException("Invalid PNG signature: " + path);
            int width = ReadInt(bytes, 16), height = ReadInt(bytes, 20);
            if (width != page.width || height != page.height)
                throw new InvalidDataException("PNG dimensions do not match atlas: " + path);
            if (bytes[25] != 6 && bytes[25] != 4)
                throw new InvalidDataException("Expected an explicit alpha channel in " + path);
            report.textures.Add(new TextureReport {
                name = Path.GetFileName(path), width = width, height = height,
                hasAlphaChannel = true, sha256 = Validator.Hash(path)
            });
            page.rendererObject = path;
        }
        public void Unload(object texture) { }
        private static int ReadInt(byte[] bytes, int offset) {
            return (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
        }
    }
    public static class Validator {
        public static PoseExport LastPoseExport { get; private set; }
        public static string Hash(string path) {
            using (var algorithm = SHA256.Create())
            using (var input = File.OpenRead(path))
                return BitConverter.ToString(algorithm.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
        public static Report Run(string assetStem, string[] requiredAnimations) {
            var report = new Report { generatedUtc = DateTime.UtcNow.ToString("o") };
            LastPoseExport = new PoseExport();
            try {
                report.skeletonSha256 = Hash(assetStem + ".json");
                report.atlasSha256 = Hash(assetStem + ".atlas.txt");
                var atlas = new Atlas(assetStem + ".atlas.txt", new PngMetadataLoader(report));
                report.regionCount = atlas.Regions.Count;
                var regionNames = new HashSet<string>();
                foreach (var region in atlas.Regions) {
                    if (!regionNames.Add(region.name)) throw new InvalidDataException("Duplicate atlas region: " + region.name);
                    int width = region.degrees == 90 ? region.height : region.width;
                    int height = region.degrees == 90 ? region.width : region.height;
                    if (region.x < 0 || region.y < 0 || width <= 0 || height <= 0 ||
                        region.x + width > region.page.width || region.y + height > region.page.height)
                        throw new InvalidDataException("Atlas region outside page: " + region.name);
                }
                var loader = new SkeletonJson(atlas) { Scale = 1 };
                SkeletonData data = loader.ReadSkeletonData(assetStem + ".json");
                report.skeletonVersion = data.Version;
                report.boneCount = data.Bones.Count;
                report.slotCount = data.Slots.Count;
                foreach (var bone in data.Bones) LastPoseExport.boneNames.Add(bone.Name);
                if (!data.Version.StartsWith("4.3.", StringComparison.Ordinal))
                    throw new InvalidDataException("Project requires Spine 4.3 data, got " + data.Version);
                if (data.Animations.Count == 0) throw new InvalidDataException("No animations loaded.");
                foreach (string name in requiredAnimations ?? new string[0])
                    if (data.FindAnimation(name) == null) report.errors.Add("Missing required animation: " + name);
                foreach (var animation in data.Animations) {
                    try { report.animations.Add(Sample(data, animation, report)); }
                    catch (Exception ex) { report.errors.Add(animation.Name + ": " + ex.Message); }
                }
                atlas.Dispose();
                report.passed = report.errors.Count == 0;
            } catch (Exception ex) {
                report.errors.Add(ex.ToString());
                report.passed = false;
            }
            return report;
        }
        private static AnimationReport Sample(SkeletonData data, Spine.Animation animation, Report report) {
            if (!Finite(animation.Duration) || animation.Duration <= 0)
                throw new InvalidDataException("Animation duration is not positive.");
            var result = new AnimationReport {
                name = animation.Name, duration = animation.Duration, timelineCount = animation.Timelines.Count
            };
            var skeleton = new Skeleton(data);
            var poses = new AnimationPoses { name = animation.Name, duration = animation.Duration };
            LastPoseExport.animations.Add(poses);
            var events = new ExposedList<Spine.Event>();
            int steps = (int)Math.Ceiling(animation.Duration * 60);
            float[] vertices = null;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            var start = new float[skeleton.Bones.Count * 2];
            float last = -1;
            for (int frame = 0; frame <= steps; frame++) {
                float time = Math.Min(frame / 60f, animation.Duration);
                skeleton.SetupPose();
                events.Clear();
                animation.Apply(skeleton, last, time, false, events, 1, MixFrom.Setup, false, false, false);
                skeleton.UpdateWorldTransform(Physics.None);
                var poseFrame = new PoseFrame { time = time, bones = new float[skeleton.Bones.Count][] };
                poses.frames.Add(poseFrame);
                for (int i = 0; i < skeleton.Bones.Count; i++) {
                    var pose = skeleton.Bones.Items[i].AppliedPose;
                    poseFrame.bones[i] = new[] { pose.A, pose.B, pose.C, pose.D, pose.WorldX, pose.WorldY };
                    if (!Finite(pose.WorldX) || !Finite(pose.WorldY) || !Finite(pose.A) || !Finite(pose.B) || !Finite(pose.C) || !Finite(pose.D))
                        throw new InvalidDataException("Non-finite world transform at " + time + "s.");
                    if (frame == 0) { start[i * 2] = pose.WorldX; start[i * 2 + 1] = pose.WorldY; }
                    float dx = pose.WorldX - start[i * 2], dy = pose.WorldY - start[i * 2 + 1];
                    result.maximumBoneDisplacement = Math.Max(result.maximumBoneDisplacement, (float)Math.Sqrt(dx * dx + dy * dy));
                }
                foreach (var slot in skeleton.DrawOrder.AppliedPose) {
                    var attachment = slot.AppliedPose.Attachment as RegionAttachment;
                    if (attachment == null) continue;
                    var color = slot.AppliedPose.GetColor();
                    var attachmentColor = attachment.GetColor();
                    var quad = new float[8];
                    attachment.ComputeWorldVertices(slot, attachment.GetOffsets(slot.AppliedPose), quad, 0);
                    poseFrame.slots.Add(new SlotFrame {
                        name = slot.Data.Name, path = attachment.Path, blend = slot.Data.BlendMode.ToString(),
                        color = new[] { color.r * attachmentColor.r, color.g * attachmentColor.g, color.b * attachmentColor.b, color.a * attachmentColor.a },
                        vertices = quad,
                        uvs = (float[])attachment.Sequence.GetUVs(attachment.Sequence.ResolveIndex(slot.AppliedPose)).Clone()
                    });
                }
                float x, y, width, height;
                skeleton.GetBounds(out x, out y, out width, out height, ref vertices);
                if (!Finite(x) || !Finite(y) || !Finite(width) || !Finite(height) || width <= 0 || height <= 0)
                    throw new InvalidDataException("Invalid rendered bounds at " + time + "s.");
                minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                maxX = Math.Max(maxX, x + width); maxY = Math.Max(maxY, y + height);
                foreach (var e in events)
                    result.events.Add(new EventReport { name = e.Data.Name, time = e.Time, integer = e.Int, text = e.String });
                last = time;
                result.frames++;
                report.sampledFrames++;
            }
            result.bounds = new[] { minX, minY, maxX - minX, maxY - minY };
            return result;
        }
        private static bool Finite(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
    }
}
