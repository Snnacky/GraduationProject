using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class IsolationArtImporter
    {
        public const string DefaultSourceRoot = @"E:\AI\毕设\output\access_maze_art_v1";
        public const string ArtRoot = "Assets/AccessMaze/Art/Isolation";
        public const string GeneratedRoot = "Assets/AccessMaze/Generated/Isolation";
        public const string ArtSetPath = GeneratedRoot + "/IsolationArtSet.asset";
        private const float PixelsPerUnit = 256f;
        private const byte AlphaThreshold = 32;
        private const int Padding = 2;

        private enum Layout { Whole, SharedGrid, TightGrid, Buttons, Hud }

        private sealed class Sheet
        {
            public readonly string File;
            public readonly string Key;
            public readonly int Columns;
            public readonly int Rows;
            public readonly Layout Layout;
            public readonly string[] Names;

            public Sheet(string file, string key, int columns, int rows, Layout layout, params string[] labels)
            {
                File = file;
                Key = key;
                Columns = columns;
                Rows = rows;
                Layout = layout;
                Names = labels.Length == 0
                    ? Enumerable.Range(0, columns * rows).Select(index => key + "_" + index.ToString("D2")).ToArray()
                    : labels.Select(label => key + "_" + label).ToArray();
            }
        }

        private static readonly Sheet[] Sheets =
        {
            new Sheet("03_devices/camera_states.png", "Camera", 4, 1, Layout.SharedGrid,
                "Running", "Paused", "ReadOnly", "Alarm"),
            new Sheet("03_devices/gateway_states.png", "Gateway", 4, 1, Layout.SharedGrid,
                "Online", "Transfer", "Offline", "Alarm"),
            new Sheet("03_devices/relay_states.png", "Relay", 2, 1, Layout.SharedGrid, "Connected", "Disconnected"),
            new Sheet("03_devices/controller_states.png", "Controller", 4, 1, Layout.SharedGrid,
                "Idle", "Receiving", "Alert", "Offline"),
            new Sheet("03_devices/door_vertical_v2.png", "Door", 4, 1, Layout.SharedGrid,
                "Closed", "HalfOpen", "Open", "Locked"),
            new Sheet("03_devices/maintenance_terminal_states.png", "Maintenance", 4, 1, Layout.SharedGrid,
                "Waiting", "Connected", "Registering", "Offline"),
            new Sheet("03_devices/data_terminal_states.png", "Data", 4, 1, Layout.SharedGrid,
                "Waiting", "Uploading", "Complete", "PowerOff"),
            new Sheet("03_devices/exit_checkpoint.png", "Exit", 2, 1, Layout.SharedGrid, "Inactive", "Active"),
            new Sheet("02_environment/floor_base.png", "Floor", 1, 1, Layout.Whole),
            new Sheet("04_props/server_rack.png", "ServerRack", 1, 1, Layout.TightGrid),
            new Sheet("04_props/power_cabinet.png", "PowerCabinet", 1, 1, Layout.TightGrid),
            new Sheet("05_ui/device_icons_v2.png", "DeviceIcons", 3, 3, Layout.TightGrid),
            new Sheet("05_ui/status_icons.png", "StatusIcons", 4, 3, Layout.TightGrid),
            new Sheet("05_ui/ui_button_skin.png", "Buttons", 2, 3, Layout.Buttons,
                "Normal", "Hover", "Pressed", "Disabled", "Info", "Alarm"),
            new Sheet("05_ui/hud_components.png", "Hud", 4, 2, Layout.Hud,
                "Task", "Empty", "Occupied", "Event", "Track", "Blue", "Yellow", "Red"),
            new Sheet("06_fx/signal_pulse.png", "Pulse", 4, 1, Layout.SharedGrid),
            new Sheet("02_environment/floor_decals.png", "Decals", 4, 2, Layout.TightGrid),
            new Sheet("02_environment/wall_tiles.png", "Walls", 4, 4, Layout.TightGrid),
            new Sheet("02_environment/conduit_tiles.png", "Conduits", 4, 4, Layout.TightGrid)
        };
        private static readonly string[] FillNames = { "HudFill_Blue", "HudFill_Yellow", "HudFill_Red" };

        [MenuItem("权限迷城/导入隔离关正式素材")]
        public static void Import() => EnsureAssets();

        public static IsolationArtSet EnsureAssets() => EnsureAssets(DefaultSourceRoot);

        public static IsolationArtSet EnsureAssets(string sourceRoot)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再导入隔离关素材。");
            if (string.IsNullOrWhiteSpace(sourceRoot))
                throw new ArgumentException("素材源目录不能为空。", nameof(sourceRoot));
            sourceRoot = Path.GetFullPath(sourceRoot);
            // 先校验全部源文件，缺失时不创建文件夹、不复制，也不修改导入配置。
            foreach (Sheet sheet in Sheets)
                if (!File.Exists(Path.Combine(sourceRoot, sheet.File)))
                    throw new FileNotFoundException("隔离关正式素材不完整：" + sheet.File,
                        Path.Combine(sourceRoot, sheet.File));
            UnityEngine.Object existingAsset = AssetDatabase.LoadMainAssetAtPath(ArtSetPath);
            if (existingAsset != null && !(existingAsset is IsolationArtSet))
                throw new InvalidDataException("隔离关素材集路径已被其他类型资源占用：" + ArtSetPath);
            // 已导入资源只校验类型与分片模式，不覆盖人工调整的纹理参数。
            foreach (Sheet sheet in Sheets)
            {
                string path = ArtRoot + "/" + sheet.File;
                AssetImporter existingImporter = AssetImporter.GetAtPath(path);
                if (existingImporter != null)
                    ValidateImporter(existingImporter as TextureImporter, sheet.Layout == Layout.Whole, path);
            }

            var imported = new Dictionary<string, Sprite[]>(Sheets.Length, StringComparer.Ordinal);
            foreach (Sheet sheet in Sheets)
            {
                string path = ArtRoot + "/" + sheet.File;
                ImportSheet(sourceRoot, sheet, path);
                imported.Add(sheet.Key, LoadOrderedSprites(path, sheet.Names, sheet.Layout == Layout.Whole));
            }
            EnsureFolder(GeneratedRoot);
            var set = existingAsset as IsolationArtSet;
            bool created = set == null;
            if (created)
            {
                set = ScriptableObject.CreateInstance<IsolationArtSet>();
                AssetDatabase.CreateAsset(set, ArtSetPath);
            }
            bool changed = Bind(set, imported);
            if (created || changed)
            {
                EditorUtility.SetDirty(set);
                AssetDatabase.SaveAssetIfDirty(set);
            }
            return set;
        }

        private static bool Bind(IsolationArtSet set, Dictionary<string, Sprite[]> imported)
        {
            bool changed = false;
            changed |= Assign(ref set.Camera, imported["Camera"]);
            changed |= Assign(ref set.Gateway, imported["Gateway"]);
            changed |= Assign(ref set.Relay, imported["Relay"]);
            changed |= Assign(ref set.Controller, imported["Controller"]);
            changed |= Assign(ref set.Door, imported["Door"]);
            changed |= Assign(ref set.Maintenance, imported["Maintenance"]);
            changed |= Assign(ref set.Data, imported["Data"]);
            changed |= Assign(ref set.Exit, imported["Exit"]);
            changed |= Assign(ref set.DeviceIcons, imported["DeviceIcons"]);
            changed |= Assign(ref set.StatusIcons, imported["StatusIcons"]);
            changed |= Assign(ref set.Buttons, imported["Buttons"]);
            changed |= Assign(ref set.Hud, imported["Hud"]);
            changed |= Assign(ref set.Pulse, imported["Pulse"]);
            changed |= Assign(ref set.Decals, imported["Decals"]);
            changed |= Assign(ref set.Walls, imported["Walls"]);
            changed |= Assign(ref set.Conduits, imported["Conduits"]);
            changed |= Assign(ref set.Floor, imported["Floor"][0]);
            changed |= Assign(ref set.ServerRack, imported["ServerRack"][0]);
            changed |= Assign(ref set.PowerCabinet, imported["PowerCabinet"][0]);
            changed |= Assign(ref set.HudTrack, set.Hud[4]);
            changed |= Assign(ref set.HudFills,
                LoadOrderedSprites(ArtRoot + "/05_ui/hud_components.png", FillNames, false));
            return changed;
        }

        private static bool Assign(ref Sprite[] target, Sprite[] value)
        {
            if (target != null && target.SequenceEqual(value)) return false;
            target = value;
            return true;
        }

        private static bool Assign(ref Sprite target, Sprite value)
        {
            if (target == value) return false;
            target = value;
            return true;
        }

        private static void ImportSheet(string sourceRoot, Sheet sheet, string path)
        {
            bool firstImport = !File.Exists(path + ".meta") && AssetImporter.GetAtPath(path) == null;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            string source = Path.Combine(sourceRoot, sheet.File);
            // 只替换有字节差异的 PNG，始终保留原 .meta 与 GUID。
            bool copied = !SameContent(source, path);
            if (copied) File.Copy(source, path, true);
            if (copied || AssetImporter.GetAtPath(path) == null)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidDataException("无法创建纹理导入器：" + path);
            if (firstImport) ConfigureNewImporter(importer, sheet.Layout == Layout.Whole);
            ValidateImporter(importer, sheet.Layout == Layout.Whole, path);
            if (sheet.Layout == Layout.Whole) return;

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null) throw new InvalidDataException("纹理不支持 Sprite 编辑数据：" + path);
            provider.InitSpriteEditorDataProvider();
            var rectangles = new List<SpriteRect>(provider.GetSpriteRects());
            var expectedNames = sheet.Layout == Layout.Hud ? sheet.Names.Concat(FillNames) : sheet.Names;
            var missingNames = new HashSet<string>(expectedNames, StringComparer.Ordinal);
            foreach (SpriteRect rect in rectangles) missingNames.Remove(rect.name);
            // 已存在的裁切、轴心、边界和标识全部保留；仅补齐尚未定义的切片。
            if (missingNames.Count == 0) return;
            SpriteRect[] generated = SliceSource(path, sheet);
            foreach (SpriteRect rect in generated)
                if (missingNames.Contains(rect.name)) rectangles.Add(rect);
            provider.SetSpriteRects(rectangles.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (names == null) throw new InvalidDataException("纹理缺少 Sprite 标识数据接口：" + path);
            names.SetNameFileIdPairs(rectangles.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }

        private static void ValidateImporter(TextureImporter importer, bool whole, string path)
        {
            SpriteImportMode mode = whole ? SpriteImportMode.Single : SpriteImportMode.Multiple;
            if (importer == null || importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != mode)
                throw new InvalidDataException("现有隔离关纹理的类型或切片模式不匹配，请在 Inspector 中修正为 Sprite (2D and UI) / "
                    + mode + " 后重试：" + path);
        }

        private static void ConfigureNewImporter(TextureImporter importer, bool whole)
        {
            // 设置快照同时包含 PPU、纹理类型等字段，先写入网格参数再逐项设置首次导入默认值。
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = whole ? SpriteImportMode.Single : SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.wrapMode = whole ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        private static SpriteRect[] SliceSource(string path, Sheet sheet)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
                    throw new InvalidDataException("PNG 解码失败：" + path);
                Color32[] pixels = texture.GetPixels32();
                int count = sheet.Columns * sheet.Rows;
                var cells = new RectInt[count];
                var content = new RectInt[count];
                for (int index = 0; index < count; index++)
                {
                    cells[index] = Cell(texture.width, texture.height, sheet, index);
                    content[index] = VisibleBounds(pixels, texture.width, cells[index]);
                }
                if (sheet.Layout == Layout.SharedGrid)
                    ShareCanvas(cells, content);
                var result = new List<SpriteRect>(count + (sheet.Layout == Layout.Hud ? 3 : 0));
                for (int index = 0; index < count; index++)
                {
                    RectInt rect = sheet.Layout == Layout.SharedGrid ? content[index] : Expand(content[index], cells[index]);
                    Vector4 border = sheet.Layout == Layout.Buttons
                        ? new Vector4(Mathf.Ceil(rect.width * 0.23f), Mathf.Ceil(rect.height * 0.38f),
                            Mathf.Ceil(rect.width * 0.23f), Mathf.Ceil(rect.height * 0.38f))
                        : Vector4.zero;
                    result.Add(NewSprite(sheet.Names[index], rect, border));
                }
                if (sheet.Layout == Layout.Hud)
                    for (int color = 0; color < 3; color++)
                        result.Add(NewSprite(FillNames[color], FillBounds(pixels, texture.width, content[5 + color], color),
                            Vector4.zero));
                return result.ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        private static RectInt Cell(int width, int height, Sheet sheet, int index)
        {
            int column = index % sheet.Columns;
            int row = index / sheet.Columns;
            int left = column * width / sheet.Columns;
            int right = (column + 1) * width / sheet.Columns;
            int top = height - row * height / sheet.Rows;
            int bottom = height - (row + 1) * height / sheet.Rows;
            if (sheet.Layout == Layout.Hud)
            {
                // 原图上方大幅留白，两内容行以实测空隙分开，再分别裁切实际轮廓。
                int split = Mathf.RoundToInt(height * 0.45f);
                top = row == 0 ? height : split;
                bottom = row == 0 ? split : 0;
                if (row == 0)
                {
                    // 首行的宽任务条与事件条越过四等分边界，以真实列间空隙划分。
                    float[] edges = { 0f, 0.28f, 0.50f, 0.73f, 1f };
                    left = Mathf.RoundToInt(width * edges[column]);
                    right = Mathf.RoundToInt(width * edges[column + 1]);
                }
            }
            return new RectInt(left, bottom, right - left, top - bottom);
        }

        private static RectInt VisibleBounds(Color32[] pixels, int width, RectInt cell)
        {
            int left = cell.xMax, bottom = cell.yMax, right = -1, top = -1;
            for (int y = cell.yMin; y < cell.yMax; y++)
                for (int x = cell.xMin; x < cell.xMax; x++)
                    if (pixels[y * width + x].a >= AlphaThreshold)
                    {
                        left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y);
                        right = Mathf.Max(right, x); top = Mathf.Max(top, y);
                    }
            if (right < left) throw new InvalidDataException("图集包含空白内容格：" + cell);
            return new RectInt(left, bottom, right - left + 1, top - bottom + 1);
        }

        private static void ShareCanvas(RectInt[] cells, RectInt[] content)
        {
            int left = int.MaxValue, bottom = int.MaxValue, right = 0, top = 0;
            int width = int.MaxValue, height = int.MaxValue;
            for (int index = 0; index < cells.Length; index++)
            {
                RectInt cell = cells[index], rect = content[index];
                left = Mathf.Min(left, rect.xMin - cell.xMin);
                bottom = Mathf.Min(bottom, rect.yMin - cell.yMin);
                right = Mathf.Max(right, rect.xMax - cell.xMin);
                top = Mathf.Max(top, rect.yMax - cell.yMin);
                width = Mathf.Min(width, cell.width); height = Mathf.Min(height, cell.height);
            }
            if (right > width || top > height)
                throw new InvalidDataException("状态轮廓越过最小格边界，需校准图集分格后再导入。");
            RectInt local = Expand(new RectInt(left, bottom, right - left, top - bottom), new RectInt(0, 0, width, height));
            // 共享合并后的画布大小；原图帧间有水平漂移，再逐帧对齐轮廓中心。
            for (int index = 0; index < content.Length; index++)
            {
                RectInt cell = cells[index], rect = content[index];
                int x = Mathf.RoundToInt(rect.center.x - local.width * 0.5f);
                int y = Mathf.RoundToInt(rect.center.y - local.height * 0.5f);
                x = Mathf.Clamp(x, cell.xMin, cell.xMax - local.width);
                y = Mathf.Clamp(y, cell.yMin, cell.yMax - local.height);
                content[index] = new RectInt(x, y, local.width, local.height);
            }
        }

        private static RectInt Expand(RectInt content, RectInt limit)
        {
            int left = Mathf.Max(limit.xMin, content.xMin - Padding);
            int bottom = Mathf.Max(limit.yMin, content.yMin - Padding);
            int right = Mathf.Min(limit.xMax, content.xMax + Padding);
            int top = Mathf.Min(limit.yMax, content.yMax + Padding);
            return new RectInt(left, bottom, right - left, top - bottom);
        }

        private static RectInt FillBounds(Color32[] pixels, int width, RectInt frame, int color)
        {
            // 限制在轨道中部，避免把边框下方同色指示灯混入填充内芯。
            int left = frame.xMax, bottom = frame.yMax, right = -1, top = -1;
            int yStart = frame.yMin + Mathf.CeilToInt(frame.height * 0.33f);
            int yEnd = frame.yMin + Mathf.FloorToInt(frame.height * 0.80f);
            for (int y = yStart; y < yEnd; y++)
                for (int x = frame.xMin; x < frame.xMax; x++)
                    if (IsFillColor(pixels[y * width + x], color))
                    {
                        left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y);
                        right = Mathf.Max(right, x); top = Mathf.Max(top, y);
                    }
            if (right - left < 8 || top - bottom < 8)
                throw new InvalidDataException("无法定位 HUD 彩色填充内芯，需检查正式图集。");
            // 向内收两像素，只保留完整色块，不包含抗锯齿边缘与边框。
            return new RectInt(left + 2, bottom + 2, right - left - 3, top - bottom - 3);
        }

        private static bool IsFillColor(Color32 pixel, int color)
        {
            if (pixel.a < AlphaThreshold) return false;
            if (color == 0) return pixel.g >= 145 && pixel.b >= 160 && pixel.r < 120;
            if (color == 1) return pixel.r >= 160 && pixel.g >= 135 && pixel.b < 100;
            return pixel.r >= 170 && pixel.g < 125 && pixel.b < 150;
        }

        private static SpriteRect NewSprite(string name, RectInt rect, Vector4 border) => new SpriteRect
        {
            name = name,
            spriteID = GUID.Generate(),
            rect = new Rect(rect.x, rect.y, rect.width, rect.height),
            alignment = SpriteAlignment.Center,
            pivot = new Vector2(0.5f, 0.5f),
            border = border
        };

        private static Sprite[] LoadOrderedSprites(string path, string[] names, bool whole)
        {
            Sprite[] available = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            if (whole)
            {
                if (available.Length != 1) throw new InvalidDataException("整图纹理未导入为单个 Sprite：" + path);
                return available;
            }
            var result = new Sprite[names.Length];
            for (int index = 0; index < names.Length; index++)
            {
                result[index] = Array.Find(available, item => item.name == names[index]);
                if (result[index] == null) throw new InvalidDataException("缺少正式素材切片：" + names[index]);
            }
            return result;
        }

        private static bool SameContent(string source, string destination)
        {
            if (!File.Exists(destination) || new FileInfo(source).Length != new FileInfo(destination).Length) return false;
            using (SHA256 hash = SHA256.Create())
            using (FileStream sourceStream = File.OpenRead(source))
            using (FileStream destinationStream = File.OpenRead(destination))
                return hash.ComputeHash(sourceStream).SequenceEqual(hash.ComputeHash(destinationStream));
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            if (slash <= 0) throw new InvalidDataException("资源目录必须位于 Assets 下：" + path);
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
