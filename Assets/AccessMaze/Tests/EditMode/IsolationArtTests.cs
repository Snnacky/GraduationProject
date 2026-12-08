using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using AccessMaze.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class IsolationArtTests
    {
        [Test]
        public void 缺失源文件时先失败且不修改资源或场景()
        {
            Dictionary<string, string> before = Snapshot();
            Scene scene = SceneManager.GetActiveScene();
            bool dirty = scene.isDirty;
            string missing = Path.Combine(Path.GetTempPath(), "AccessMaze_MissingArt_" + Guid.NewGuid().ToString("N"));
            Assert.Throws<FileNotFoundException>(() => IsolationArtImporter.EnsureAssets(missing));
            Assert.That(Snapshot(), Is.EquivalentTo(before));
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(scene.handle));
            Assert.That(scene.isDirty, Is.EqualTo(dirty));
        }

        [Test]
        public void 正式素材数量与导入格式符合隔离关约定()
        {
            IsolationArtSet set = ImportAvailableSource();
            Assert.That(set.Camera.Length, Is.EqualTo(4));
            Assert.That(set.Gateway.Length, Is.EqualTo(4));
            Assert.That(set.Relay.Length, Is.EqualTo(2));
            Assert.That(set.Controller.Length, Is.EqualTo(4));
            Assert.That(set.Door.Length, Is.EqualTo(4));
            Assert.That(set.Maintenance.Length, Is.EqualTo(4));
            Assert.That(set.Data.Length, Is.EqualTo(4));
            Assert.That(set.Exit.Length, Is.EqualTo(2));
            Assert.That(set.DeviceIcons.Length, Is.EqualTo(9));
            Assert.That(set.StatusIcons.Length, Is.EqualTo(12));
            Assert.That(set.Buttons.Length, Is.EqualTo(6));
            Assert.That(set.Hud.Length, Is.EqualTo(8));
            Assert.That(set.HudFills.Length, Is.EqualTo(3));
            Assert.That(set.Pulse.Length, Is.EqualTo(4));
            Assert.That(set.Decals.Length, Is.EqualTo(8));
            Assert.That(set.Walls.Length, Is.EqualTo(16));
            Assert.That(set.Conduits.Length, Is.EqualTo(16));
            Assert.That(set.Conduits.Select(sprite => sprite.name), Is.EqualTo(
                Enumerable.Range(0, 16).Select(index => "Conduits_" + index.ToString("D2"))));
            Assert.That(set.Floor, Is.Not.Null);
            Assert.That(set.ServerRack, Is.Not.Null);
            Assert.That(set.PowerCabinet, Is.Not.Null);
            Assert.That(set.HudTrack, Is.SameAs(set.Hud[4]));
            foreach (var field in typeof(IsolationArtSet).GetFields())
                if (field.FieldType == typeof(Sprite[]))
                    Assert.That(((Sprite[])field.GetValue(set)).All(sprite => sprite != null), Is.True, field.Name);
            Assert.That(set.Camera.Select(sprite => sprite.name), Is.EqualTo(new[]
                { "Camera_Running", "Camera_Paused", "Camera_ReadOnly", "Camera_Alarm" }));
            Assert.That(set.Door.All(sprite => AssetDatabase.GetAssetPath(sprite)
                .EndsWith("/door_vertical_v2.png", StringComparison.Ordinal)), Is.True);
            Assert.That(set.Buttons.Select(sprite => sprite.name), Is.EqualTo(new[]
                { "Buttons_Normal", "Buttons_Hover", "Buttons_Pressed", "Buttons_Disabled", "Buttons_Info", "Buttons_Alarm" }));

            string[] textures = AssetDatabase.FindAssets("t:Texture2D", new[] { IsolationArtImporter.ArtRoot });
            Assert.That(textures.Length, Is.EqualTo(19));
            foreach (string guid in textures)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(256f), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(path.EndsWith("/floor_base.png", StringComparison.Ordinal)
                    ? SpriteImportMode.Single : SpriteImportMode.Multiple), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.maxTextureSize, Is.EqualTo(4096), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.isReadable, Is.False, path);
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
            }
            Assert.That(set.Camera[0].texture.width, Is.EqualTo(2179));
            Assert.That(set.Camera[0].texture.height, Is.EqualTo(722));
        }

        [Test]
        public void 状态共用画布且按钮中心与进度内芯可单独伸缩()
        {
            IsolationArtSet set = ImportAvailableSource();
            Sprite[][] groups = { set.Camera, set.Gateway, set.Relay, set.Controller, set.Door,
                set.Maintenance, set.Data, set.Exit, set.Pulse };
            foreach (Sprite[] group in groups)
                foreach (Sprite sprite in group)
                {
                    Assert.That(sprite.rect.size, Is.EqualTo(group[0].rect.size), sprite.name);
                    Assert.That(sprite.pivot, Is.EqualTo(sprite.rect.size * 0.5f), sprite.name);
                }
            foreach (Sprite button in set.Buttons)
            {
                Assert.That(button.border.x, Is.GreaterThan(0f));
                Assert.That(button.border.y, Is.GreaterThan(0f));
                Assert.That(button.border.z, Is.GreaterThan(0f));
                Assert.That(button.border.w, Is.GreaterThan(0f));
                Assert.That(button.border.x + button.border.z, Is.LessThan(button.rect.width));
                Assert.That(button.border.y + button.border.w, Is.LessThan(button.rect.height));
            }
            for (int color = 0; color < 3; color++)
            {
                Sprite fill = set.HudFills[color];
                Rect frame = set.Hud[5 + color].rect;
                Assert.That(fill.border, Is.EqualTo(Vector4.zero));
                Assert.That(fill.rect.xMin, Is.GreaterThan(frame.xMin));
                Assert.That(fill.rect.xMax, Is.LessThan(frame.xMax));
                Assert.That(fill.rect.yMin, Is.GreaterThan(frame.yMin));
                Assert.That(fill.rect.yMax, Is.LessThan(frame.yMax));
                Assert.That(fill.rect.height, Is.LessThan(frame.height * 0.5f));
                Assert.That(fill.rect.width / fill.rect.height, Is.GreaterThan(3f));
            }
            // 首行槽位应为独立方框，不能混入任务条或事件条的越界像素。
            Assert.That(set.Hud[1].rect.width / set.Hud[1].rect.height, Is.InRange(0.8f, 1.1f));
            Assert.That(set.Hud[2].rect.width / set.Hud[2].rect.height, Is.InRange(0.8f, 1.1f));
        }

        [Test]
        public void 重复导入保留文件时间戳切片标识与当前场景()
        {
            IsolationArtSet set = ImportAvailableSource();
            var spriteIds = AssetDatabase.FindAssets("t:Texture2D", new[] { IsolationArtImporter.ArtRoot })
                .SelectMany(guid => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)).OfType<Sprite>())
                .ToDictionary(sprite => AssetDatabase.GetAssetPath(sprite) + ":" + sprite.name,
                    GlobalObjectId.GetGlobalObjectIdSlow);
            string setId = GlobalObjectId.GetGlobalObjectIdSlow(set).ToString();
            Dictionary<string, string> before = Snapshot();
            Scene scene = SceneManager.GetActiveScene();
            bool dirty = scene.isDirty;

            IsolationArtImporter.EnsureAssets();
            IsolationArtSet repeated = IsolationArtImporter.EnsureAssets();

            Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(repeated).ToString(), Is.EqualTo(setId));
            Assert.That(Snapshot(), Is.EquivalentTo(before));
            foreach (var pair in spriteIds)
            {
                int separator = pair.Key.LastIndexOf(':');
                string path = pair.Key.Substring(0, separator);
                string name = pair.Key.Substring(separator + 1);
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(item => item.name == name);
                Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(sprite), Is.EqualTo(pair.Value), name);
            }
            Assert.That(SceneManager.GetActiveScene().handle, Is.EqualTo(scene.handle));
            Assert.That(scene.isDirty, Is.EqualTo(dirty));
        }

        [Test]
        public void 重复接入保留自定义纹理参数并在验证后恢复()
        {
            ImportAvailableSource();
            string path = IsolationArtImporter.ArtRoot + "/03_devices/camera_states.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            float originalPpu = importer.spritePixelsPerUnit;
            FilterMode originalFilter = importer.filterMode;
            int originalMaxSize = importer.maxTextureSize;
            try
            {
                importer.spritePixelsPerUnit = 173f;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 8192;
                importer.SaveAndReimport();
                Dictionary<string, string> calibrated = Snapshot();

                IsolationArtImporter.EnsureAssets();
                IsolationArtImporter.EnsureAssets();

                importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(173f));
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear));
                Assert.That(importer.maxTextureSize, Is.EqualTo(8192));
                Assert.That(Snapshot(), Is.EquivalentTo(calibrated));
            }
            finally
            {
                // 无论断言是否失败，恢复测试前的美术参数，避免影响其他测试或当前工程。
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.spritePixelsPerUnit = originalPpu;
                importer.filterMode = originalFilter;
                importer.maxTextureSize = originalMaxSize;
                importer.SaveAndReimport();
            }
        }

        private static IsolationArtSet ImportAvailableSource()
        {
            if (!Directory.Exists(IsolationArtImporter.DefaultSourceRoot))
                Assert.Ignore("本机未提供正式 V1 源目录，跳过资源集成验证。");
            return IsolationArtImporter.EnsureAssets();
        }

        private static Dictionary<string, string> Snapshot()
        {
            var snapshot = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] roots = { IsolationArtImporter.ArtRoot, IsolationArtImporter.GeneratedRoot };
            using (SHA256 hash = SHA256.Create())
                foreach (string root in roots)
                {
                    if (!Directory.Exists(root)) continue;
                    foreach (string path in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                    {
                        using (FileStream stream = File.OpenRead(path))
                            snapshot[path] = File.GetLastWriteTimeUtc(path).Ticks + ":" + Convert.ToBase64String(hash.ComputeHash(stream));
                    }
                }
            return snapshot;
        }
    }
}
