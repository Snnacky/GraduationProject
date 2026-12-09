using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace IsometricPrototype.Editor
{
    public static class IsometricArtV3Importer
    {
        public const string RootDir = "Assets/IsometricPrototype";
        public const string ArtV3Dir = RootDir + "/Art/IsoV3";
        public const string TilesV3Dir = RootDir + "/Tiles/IsoV3";
        public const string CatalogAssetPath = RootDir + "/IsometricArtCatalog.asset";
        public const float PixelsPerUnit = 256f;

        /// <summary>标准 256×256 立体格子的底面中心归一化枢轴 Y。</summary>
        public const float DoorBasePivotY = 0.25f;
        /// <summary>远侧门框与门槛的局部 Y 排序偏移（对应远侧门柱接地中心，配合枢轴补偿实现 0px 位移）。</summary>
        public const float DoorBackFrameLocalY = +0.11f;
        /// <summary>滑门门板与顶部过梁的局部 Y 排序偏移（穿门中心走在过梁下方，门外靠近时不被误盖头）。</summary>
        public const float DoorPanelsLocalY = -0.08f;
        /// <summary>近侧门框与读卡器的局部 Y 排序偏移（对应近侧门柱接地中心）。</summary>
        public const float DoorFrontJambLocalY = -0.12f;

        private const string LibraryTexturesRelPath = "AI/设计素材库/iso_v3/textures";

        private static readonly string[] FloorNames =
        {
            "iso_floor_main_a", "iso_floor_main_b", "iso_floor_safe_alcove", "iso_floor_monitor_zone",
            "iso_floor_vent_grate", "iso_floor_access_hatch", "iso_floor_caution_nesw", "iso_floor_caution_nwse"
        };

        private static readonly string[] WallModuleNames =
        {
            "pillar", "straight_nesw", "straight_nwse", "corner_n",
            "corner_s", "corner_w", "corner_e", "t_ne",
            "t_nw", "t_se", "t_sw", "cross"
        };

        private static readonly string[] WallDetailNames =
        {
            "iso_wall_end_ne", "iso_wall_end_sw", "iso_wall_end_nw", "iso_wall_end_se",
            "iso_wall_panel_nesw", "iso_wall_panel_nwse", "iso_wall_low_glass_nesw", "iso_wall_low_glass_nwse"
        };

        private static readonly string[] ConduitExtraNames =
        {
            "iso_conduit_cut_nesw", "iso_conduit_cut_nwse", "iso_conduit_riser_sw_online", "iso_conduit_riser_sw_offline",
            "iso_conduit_riser_se_online", "iso_conduit_riser_se_offline", "iso_conduit_port_online", "iso_conduit_port_offline"
        };

        private static readonly string[] DecalNames =
        {
            "iso_decal_arrow_ne", "iso_decal_arrow_se", "iso_decal_arrow_sw", "iso_decal_arrow_nw",
            "iso_decal_hazard_stripe", "iso_decal_maintenance_zone", "iso_decal_robot_dock", "iso_decal_checkpoint",
            "iso_decal_power_socket", "iso_decal_noise_point", "iso_decal_safe_alcove_frame", "iso_decal_exit_chevron"
        };

        private static readonly string[] ShadowNames =
        {
            "iso_shadow_character", "iso_shadow_device_small", "iso_shadow_device_large", "iso_shadow_wall_ao"
        };

        private static readonly string[] PropNames =
        {
            "iso_prop_server_rack_se", "iso_prop_server_rack_sw", "iso_prop_server_rack_alert_se", "iso_prop_server_rack_offline_sw",
            "iso_prop_power_cabinet_se", "iso_prop_power_cabinet_sw", "iso_prop_junction_box_se", "iso_prop_cable_crate_sw"
        };

        [MenuItem("Tools/Import Isometric V3 Art Catalog")]
        public static IsometricArtCatalog ImportAll()
        {
            EnsureFolders();
            SyncFromDesignLibraryIfPresent();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Slice all 21 sprite sheets with exact Pivots & 2:1 Diamond Custom Physics Shapes
            SliceGridSheet(ArtV3Dir + "/iso_floors.png", 4, 2, 256, 128, new Vector2(0.5f, 0.5f), FloorNames, PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_walls_full.png", 4, 3, 256, 256, new Vector2(0.5f, 0.25f), Prefix("iso_wall_full_", WallModuleNames), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_walls_low.png", 4, 3, 256, 256, new Vector2(0.5f, 0.25f), Prefix("iso_wall_low_", WallModuleNames), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_walls_detail.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), WallDetailNames, PhysicsShapeMode.Diamond256);

            SliceGridSheet(ArtV3Dir + "/iso_conduits_online.png", 4, 4, 256, 128, new Vector2(0.5f, 0.5f), Numbered("iso_conduit_online_", 16), PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_conduits_offline.png", 4, 4, 256, 128, new Vector2(0.5f, 0.5f), Numbered("iso_conduit_offline_", 16), PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_conduits_extras.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), ConduitExtraNames, PhysicsShapeMode.None);

            SliceGridSheet(ArtV3Dir + "/iso_floor_decals.png", 4, 3, 256, 128, new Vector2(0.5f, 0.5f), DecalNames, PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_signal_pulse.png", 4, 1, 256, 128, new Vector2(0.5f, 0.5f), Numbered("iso_signal_pulse_", 4), PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_shadows.png", 4, 1, 128, 64, new Vector2(0.5f, 0.5f), ShadowNames, PhysicsShapeMode.None);

            SliceGridSheet(ArtV3Dir + "/iso_door_composite.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_door", "nesw", "nwse", new[] { "closed", "half_open", "open", "locked" }), PhysicsShapeMode.None);

            // 三层门按部件实际接地点与过梁遮挡关系设置补偿枢轴：
            // BackFrame (+0.11 / pivot 0.36)、Panels+Lintel (-0.08 / pivot 0.17)、FrontJamb (-0.12 / pivot 0.13)，
            // 与子物体 localPosition.y 严格抵消，实现 0.000px 视觉位移与双向穿门精准遮挡。
            Vector2[] doorLayerRowPivots =
            {
                new Vector2(0.5f, DoorBasePivotY + DoorBackFrameLocalY), // Row 0: 远侧门柱 + 门槛滑轨（配 localPosition.y = +0.11）
                new Vector2(0.5f, DoorBasePivotY + DoorPanelsLocalY),    // Row 1: 滑门门板 + 顶部过梁（配 localPosition.y = -0.08）
                new Vector2(0.5f, DoorBasePivotY + DoorFrontJambLocalY)  // Row 2: 近侧门柱 + 读卡器（配 localPosition.y = -0.12）
            };
            SliceGridSheetPerRowPivot(ArtV3Dir + "/iso_door_nesw_layers.png", 4, 3, 256, 256, doorLayerRowPivots, DoorLayerNames("nesw"), PhysicsShapeMode.None);
            SliceGridSheetPerRowPivot(ArtV3Dir + "/iso_door_nwse_layers.png", 4, 3, 256, 256, doorLayerRowPivots, DoorLayerNames("nwse"), PhysicsShapeMode.None);

            SliceGridSheet(ArtV3Dir + "/iso_camera.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_camera", "se", "sw", new[] { "active", "paused", "readonly", "alert" }), PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_gateway.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_gateway", "se", "sw", new[] { "online", "transmitting", "offline", "alert" }), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_relay.png", 4, 1, 256, 256, new Vector2(0.5f, 0.25f), new[] { "iso_relay_se_connected", "iso_relay_se_disconnected", "iso_relay_sw_connected", "iso_relay_sw_disconnected" }, PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_controller.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_controller", "se", "sw", new[] { "standby", "receiving", "alert", "offline" }), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_maintenance_terminal.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_maint", "se", "sw", new[] { "idle", "connected", "registering", "offline" }), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_data_terminal.png", 4, 2, 256, 256, new Vector2(0.5f, 0.25f), DualStateNames("iso_data", "se", "sw", new[] { "waiting", "uploading", "completed", "unpowered" }), PhysicsShapeMode.Diamond256);
            SliceGridSheet(ArtV3Dir + "/iso_exit_checkpoint.png", 4, 1, 256, 256, new Vector2(0.5f, 0.25f), new[] { "iso_exit_nesw_inactive", "iso_exit_nesw_active", "iso_exit_nwse_inactive", "iso_exit_nwse_active" }, PhysicsShapeMode.None);
            SliceGridSheet(ArtV3Dir + "/iso_props.png", 4, 2, 256, 320, new Vector2(0.5f, 0.20f), PropNames, PhysicsShapeMode.Diamond320);

            // 2. Create/Update Tile assets & populate IsometricArtCatalog.asset
            IsometricArtCatalog catalog = LoadOrCreateCatalog();
            catalog.FloorTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_floors.png", FloorNames, TilesV3Dir + "/Floors", Tile.ColliderType.None);
            catalog.WallFullTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_walls_full.png", Prefix("iso_wall_full_", WallModuleNames), TilesV3Dir + "/WallsFull", Tile.ColliderType.Sprite);
            catalog.WallLowTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_walls_low.png", Prefix("iso_wall_low_", WallModuleNames), TilesV3Dir + "/WallsLow", Tile.ColliderType.Sprite);
            catalog.WallDetailTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_walls_detail.png", WallDetailNames, TilesV3Dir + "/WallsDetail", Tile.ColliderType.Sprite);
            catalog.ConduitOnlineTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_conduits_online.png", Numbered("iso_conduit_online_", 16), TilesV3Dir + "/ConduitsOnline", Tile.ColliderType.None);
            catalog.ConduitOfflineTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_conduits_offline.png", Numbered("iso_conduit_offline_", 16), TilesV3Dir + "/ConduitsOffline", Tile.ColliderType.None);
            catalog.DecalTiles = CreateTilesFromSheet(ArtV3Dir + "/iso_floor_decals.png", DecalNames, TilesV3Dir + "/Decals", Tile.ColliderType.None);

            catalog.ConduitExtras = LoadOrderedSprites(ArtV3Dir + "/iso_conduits_extras.png", ConduitExtraNames);
            catalog.SignalPulseFrames = LoadOrderedSprites(ArtV3Dir + "/iso_signal_pulse.png", Numbered("iso_signal_pulse_", 4));
            catalog.Shadows = LoadOrderedSprites(ArtV3Dir + "/iso_shadows.png", ShadowNames);
            catalog.DoorComposite = LoadOrderedSprites(ArtV3Dir + "/iso_door_composite.png", DualStateNames("iso_door", "nesw", "nwse", new[] { "closed", "half_open", "open", "locked" }));
            catalog.DoorNeswLayers = LoadOrderedSprites(ArtV3Dir + "/iso_door_nesw_layers.png", DoorLayerNames("nesw"));
            catalog.DoorNwseLayers = LoadOrderedSprites(ArtV3Dir + "/iso_door_nwse_layers.png", DoorLayerNames("nwse"));
            catalog.Cameras = LoadOrderedSprites(ArtV3Dir + "/iso_camera.png", DualStateNames("iso_camera", "se", "sw", new[] { "active", "paused", "readonly", "alert" }));
            catalog.Gateways = LoadOrderedSprites(ArtV3Dir + "/iso_gateway.png", DualStateNames("iso_gateway", "se", "sw", new[] { "online", "transmitting", "offline", "alert" }));
            catalog.Relays = LoadOrderedSprites(ArtV3Dir + "/iso_relay.png", new[] { "iso_relay_se_connected", "iso_relay_se_disconnected", "iso_relay_sw_connected", "iso_relay_sw_disconnected" });
            catalog.Controllers = LoadOrderedSprites(ArtV3Dir + "/iso_controller.png", DualStateNames("iso_controller", "se", "sw", new[] { "standby", "receiving", "alert", "offline" }));
            catalog.MaintenanceTerminals = LoadOrderedSprites(ArtV3Dir + "/iso_maintenance_terminal.png", DualStateNames("iso_maint", "se", "sw", new[] { "idle", "connected", "registering", "offline" }));
            catalog.DataTerminals = LoadOrderedSprites(ArtV3Dir + "/iso_data_terminal.png", DualStateNames("iso_data", "se", "sw", new[] { "waiting", "uploading", "completed", "unpowered" }));
            catalog.ExitCheckpoints = LoadOrderedSprites(ArtV3Dir + "/iso_exit_checkpoint.png", new[] { "iso_exit_nesw_inactive", "iso_exit_nesw_active", "iso_exit_nwse_inactive", "iso_exit_nwse_active" });
            catalog.Props = LoadOrderedSprites(ArtV3Dir + "/iso_props.png", PropNames);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(CatalogAssetPath);
            Debug.Log("[IsometricArtV3Importer] Imported 21 iso_v3 sheets, Tile assets, and updated " + CatalogAssetPath);
            return catalog;
        }

        private enum PhysicsShapeMode
        {
            None,
            Diamond256,
            Diamond320
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "IsometricPrototype");
            EnsureFolder(RootDir, "Art");
            EnsureFolder(RootDir + "/Art", "IsoV3");
            EnsureFolder(RootDir, "Tiles");
            EnsureFolder(RootDir + "/Tiles", "IsoV3");
            EnsureFolder(TilesV3Dir, "Floors");
            EnsureFolder(TilesV3Dir, "WallsFull");
            EnsureFolder(TilesV3Dir, "WallsLow");
            EnsureFolder(TilesV3Dir, "WallsDetail");
            EnsureFolder(TilesV3Dir, "ConduitsOnline");
            EnsureFolder(TilesV3Dir, "ConduitsOffline");
            EnsureFolder(TilesV3Dir, "Decals");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void SyncFromDesignLibraryIfPresent()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string libDir = Path.Combine(projectRoot, LibraryTexturesRelPath);
            if (!Directory.Exists(libDir))
            {
                return;
            }

            string dstDir = Path.GetFullPath(ArtV3Dir);
            Directory.CreateDirectory(dstDir);
            foreach (string srcFile in Directory.GetFiles(libDir, "*.png"))
            {
                string dstFile = Path.Combine(dstDir, Path.GetFileName(srcFile));
                if (!File.Exists(dstFile) || File.GetLastWriteTimeUtc(srcFile) > File.GetLastWriteTimeUtc(dstFile))
                {
                    File.Copy(srcFile, dstFile, true);
                }
            }
        }

        private static void SliceGridSheet(
            string assetPath, int cols, int rows, int cellW, int cellH,
            Vector2 pivot, string[] names, PhysicsShapeMode physicsMode)
        {
            Vector2[] rowPivots = new Vector2[rows];
            for (int r = 0; r < rows; r++)
            {
                rowPivots[r] = pivot;
            }
            SliceGridSheetPerRowPivot(assetPath, cols, rows, cellW, cellH, rowPivots, names, physicsMode);
        }

        private static void SliceGridSheetPerRowPivot(
            string assetPath, int cols, int rows, int cellW, int cellH,
            Vector2[] rowPivots, string[] names, PhysicsShapeMode physicsMode)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("TextureImporter not found for " + assetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Multiple;
            settings.spritePixelsPerUnit = PixelsPerUnit;
            settings.spriteGenerateFallbackPhysicsShape = (physicsMode == PhysicsShapeMode.None);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            SpriteDataProviderFactories factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (dataProvider == null)
            {
                throw new InvalidOperationException("ISpriteEditorDataProvider unavailable for " + assetPath);
            }

            dataProvider.InitSpriteEditorDataProvider();

            // Preserve existing GUIDs by sprite name so scene/tile references stay stable across re-imports
            Dictionary<string, GUID> existingIds = new Dictionary<string, GUID>();
            SpriteRect[] oldRects = dataProvider.GetSpriteRects();
            if (oldRects != null)
            {
                foreach (SpriteRect old in oldRects)
                {
                    if (!string.IsNullOrEmpty(old.name) && !existingIds.ContainsKey(old.name))
                    {
                        existingIds.Add(old.name, old.spriteID);
                    }
                }
            }

            int total = cols * rows;
            SpriteRect[] newRects = new SpriteRect[total];
            for (int r = 0; r < rows; r++)
            {
                int unityY = (rows - 1 - r) * cellH;
                Vector2 p = rowPivots[r];
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    string spriteName = (names != null && idx < names.Length) ? names[idx] : string.Format("slice_{0}", idx);
                    GUID id = existingIds.TryGetValue(spriteName, out GUID savedId) ? savedId : GUID.Generate();

                    newRects[idx] = new SpriteRect
                    {
                        name = spriteName,
                        spriteID = id,
                        rect = new Rect(c * cellW, unityY, cellW, cellH),
                        alignment = SpriteAlignment.Custom,
                        pivot = p
                    };
                }
            }

            dataProvider.SetSpriteRects(newRects);

            if (physicsMode != PhysicsShapeMode.None && dataProvider.HasDataProvider(typeof(ISpritePhysicsOutlineDataProvider)))
            {
                ISpritePhysicsOutlineDataProvider physicsProvider = dataProvider.GetDataProvider<ISpritePhysicsOutlineDataProvider>();
                Vector2[] diamondOutline = physicsMode == PhysicsShapeMode.Diamond320
                    ? new[] { new Vector2(-128f, -96f), new Vector2(0f, -32f), new Vector2(128f, -96f), new Vector2(0f, -160f) }
                    : new[] { new Vector2(-128f, -64f), new Vector2(0f, 0f), new Vector2(128f, -64f), new Vector2(0f, -128f) };

                foreach (SpriteRect rect in newRects)
                {
                    physicsProvider.SetOutlines(rect.spriteID, new List<Vector2[]> { diamondOutline });
                }
            }

            dataProvider.Apply();
            importer.SaveAndReimport();
        }

        private static Sprite[] LoadOrderedSprites(string assetPath, string[] names)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            Dictionary<string, Sprite> lookup = new Dictionary<string, Sprite>();
            foreach (UnityEngine.Object obj in all)
            {
                if (obj is Sprite sp && !lookup.ContainsKey(sp.name))
                {
                    lookup.Add(sp.name, sp);
                }
            }

            Sprite[] ordered = new Sprite[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                if (!lookup.TryGetValue(names[i], out ordered[i]))
                {
                    throw new InvalidOperationException("Missing sliced sprite '" + names[i] + "' in " + assetPath);
                }
            }
            return ordered;
        }

        private static Tile[] CreateTilesFromSheet(string sheetPath, string[] names, string tileFolder, Tile.ColliderType colliderType)
        {
            Sprite[] sprites = LoadOrderedSprites(sheetPath, names);
            Tile[] tiles = new Tile[sprites.Length];
            for (int i = 0; i < sprites.Length; i++)
            {
                string tilePath = tileFolder + "/" + names[i] + ".asset";
                Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(tilePath);
                if (tile == null)
                {
                    tile = ScriptableObject.CreateInstance<Tile>();
                    tile.sprite = sprites[i];
                    tile.color = Color.white;
                    tile.colliderType = colliderType;
                    AssetDatabase.CreateAsset(tile, tilePath);
                }
                else
                {
                    tile.sprite = sprites[i];
                    tile.color = Color.white;
                    tile.colliderType = colliderType;
                    EditorUtility.SetDirty(tile);
                }
                tiles[i] = tile;
            }
            return tiles;
        }

        private static IsometricArtCatalog LoadOrCreateCatalog()
        {
            IsometricArtCatalog catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<IsometricArtCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }
            return catalog;
        }

        private static string[] Prefix(string prefix, string[] suffixes)
        {
            string[] result = new string[suffixes.Length];
            for (int i = 0; i < suffixes.Length; i++) result[i] = prefix + suffixes[i];
            return result;
        }

        private static string[] Numbered(string prefix, int count)
        {
            string[] result = new string[count];
            for (int i = 0; i < count; i++) result[i] = string.Format("{0}{1:D2}", prefix, i);
            return result;
        }

        private static string[] DualStateNames(string baseName, string dir0, string dir1, string[] states)
        {
            string[] result = new string[states.Length * 2];
            for (int i = 0; i < states.Length; i++)
            {
                result[i] = baseName + "_" + dir0 + "_" + states[i];
                result[states.Length + i] = baseName + "_" + dir1 + "_" + states[i];
            }
            return result;
        }

        private static string[] DoorLayerNames(string axis)
        {
            string[] states = { "closed", "half_open", "open", "locked" };
            string[] layers = { "back_frame", "panels", "front_jamb" };
            string[] result = new string[12];
            for (int l = 0; l < 3; l++)
            {
                for (int s = 0; s < 4; s++)
                {
                    result[l * 4 + s] = "iso_door_" + axis + "_" + states[s] + "_" + layers[l];
                }
            }
            return result;
        }
    }
}
