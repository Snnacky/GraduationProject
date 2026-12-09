using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

namespace IsometricPrototype.Editor
{
    public static class IsometricSceneSetup
    {
        private const string RootAssetDir = "Assets/IsometricPrototype";
        private const string ScenesAssetDir = RootAssetDir + "/Scenes";
        private const string SceneAssetPath = ScenesAssetDir + "/Isometric25DPrototype.unity";

        private const string Renderer2DAssetPath = "Assets/Settings/Renderer2D.asset";
        private const string PlayerWalkSheetPath = "Assets/AccessMaze/Art/Characters/Player/player_walk.png";
        private const string PlayerControllerPath = "Assets/AccessMaze/Generated/Player/Player.controller";

        private const int MapWidth = 18;  // x: 0..17 (~26m at ~1.45m/tile)
        private const int MapHeight = 14; // y: 0..13 (~20m at ~1.45m/tile)

        private const float PlayerRealisticScale = 0.55f;
        private const float PlayerMoveSpeed = 2.4f;
        private const float CameraOrthoSize = 2.9f;
        private const float DoorInteractRadius = 1.05f;
        private const float RelayInteractRadius = 1.10f;

        private const int MaskNE = 1; // +X
        private const int MaskSE = 2; // -Y
        private const int MaskSW = 4; // -X
        private const int MaskNW = 8; // +Y

        [MenuItem("Tools/Setup Isometric 2.5D Scene")]
        public static void SetupScene()
        {
            EnsureDirectories();
            ConfigureTransparencySorting();

            IsometricArtV3Importer.ImportAll();
            BuildAndSaveScene();

            AssetDatabase.SaveAssets();
            Debug.Log("[IsometricSceneSetup] Isometric 2.5D V3 realistic-scale 18x14 scene built: " + SceneAssetPath);
        }

        private static void EnsureDirectories()
        {
            EnsureFolder("Assets", "IsometricPrototype");
            EnsureFolder(RootAssetDir, "Scenes");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void ConfigureTransparencySorting()
        {
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                UnityEngine.Object rendererAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(Renderer2DAssetPath);
                if (rendererAsset == null)
                {
                    throw new InvalidOperationException("Renderer2D asset not found at " + Renderer2DAssetPath);
                }

                SerializedObject serializedRenderer = new SerializedObject(rendererAsset);
                SerializedProperty modeProp = serializedRenderer.FindProperty("m_TransparencySortMode");
                SerializedProperty axisProp = serializedRenderer.FindProperty("m_TransparencySortAxis");
                if (modeProp == null || axisProp == null)
                {
                    throw new InvalidOperationException("Renderer2D asset does not expose m_TransparencySortMode/m_TransparencySortAxis.");
                }

                modeProp.intValue = (int)TransparencySortMode.CustomAxis;
                axisProp.vector3Value = new Vector3(0f, 1f, 0f);
                serializedRenderer.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rendererAsset);
                AssetDatabase.SaveAssets();
            }
            else
            {
                GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
                GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);
            }
        }

        private static void BuildAndSaveScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Reload catalog & Tile assets AFTER NewScene so Unity's scene-unload pass cannot invalidate them!
            IsometricArtCatalog catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(IsometricArtV3Importer.CatalogAssetPath);
            if (catalog == null || catalog.FloorTiles == null || catalog.FloorTiles.Length < 8 || catalog.FloorTiles[0] == null)
            {
                throw new InvalidOperationException("Failed to reload IsometricArtCatalog or FloorTiles after NewScene at " + IsometricArtV3Importer.CatalogAssetPath);
            }
            if (catalog.WallFullTiles == null || catalog.WallFullTiles.Length < 12 || catalog.WallFullTiles[0] == null)
            {
                throw new InvalidOperationException("WallFullTiles missing in IsometricArtCatalog after NewScene.");
            }
            if (catalog.DoorNwseLayers == null || catalog.DoorNwseLayers.Length < 12 || catalog.DoorNwseLayers[0] == null)
            {
                throw new InvalidOperationException("DoorNwseLayers missing in IsometricArtCatalog after NewScene.");
            }

            // 1. Global Light 2D (ensures URP 2D Sprite-Lit-Default renders cleanly)
            GameObject lightGo = new GameObject("Global Light 2D");
            Light2D globalLight = lightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = Color.white;
            globalLight.intensity = 1f;

            // 2. Isometric Z as Y Grid
            GameObject gridGo = new GameObject("Grid");
            Grid grid = gridGo.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            grid.cellSwizzle = GridLayout.CellSwizzle.XYZ;

            // 3. GroundTilemap (18x14, Order = -10, Mode = Chunk)
            Tilemap groundMap = CreateTilemap(gridGo.transform, "GroundTilemap", -10, TilemapRenderer.Mode.Chunk);
            PaintFloor(groundMap, catalog);

            // 4. ConduitTilemap (Order = -8, Mode = Chunk)
            Tilemap conduitMap = CreateTilemap(gridGo.transform, "ConduitTilemap", -8, TilemapRenderer.Mode.Chunk);
            BuildConduits(conduitMap, catalog, out Vector3Int[] downstreamCells, out int[] downstreamMasks);

            // 5. DecalTilemap (Order = -7, Mode = Chunk)
            Tilemap decalMap = CreateTilemap(gridGo.transform, "DecalTilemap", -7, TilemapRenderer.Mode.Chunk);
            PaintDecals(decalMap, catalog);

            // 6. WallTilemap (Order = 0, Mode = Individual + Merged Composite Physics)
            Tilemap wallMap = CreateTilemap(gridGo.transform, "WallTilemap", 0, TilemapRenderer.Mode.Individual);
            Rigidbody2D wallBody = wallMap.gameObject.AddComponent<Rigidbody2D>();
            wallBody.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D wallCollider = wallMap.gameObject.AddComponent<TilemapCollider2D>();
            wallCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            CompositeCollider2D compositeCollider = wallMap.gameObject.AddComponent<CompositeCollider2D>();
            compositeCollider.geometryType = CompositeCollider2D.GeometryType.Polygons;
            PaintWalls(wallMap, catalog);

            groundMap.RefreshAllTiles();
            conduitMap.RefreshAllTiles();
            decalMap.RefreshAllTiles();
            wallMap.RefreshAllTiles();
            wallCollider.ProcessTilemapChanges();
            compositeCollider.GenerateGeometry();

            // Invisible perimeter boundary around cutaway floor edges (separate from WallTilemap so vision cone ignores it)
            CreateMapBoundary(gridGo.transform, groundMap);

            // 7. Player + Contact Shadow (spawns in Control Room main corridor approaching Door D1)
            // IMPORTANT: Always use Tilemap.GetCellCenterWorld (tileAnchor Z=0), NOT Grid.GetCellCenterWorld
            // (which adds Z=+0.5 and shifts Y upward by +0.125 units / 32px in Isometric Z as Y!).
            GameObject playerGo = CreatePlayer(groundMap, catalog, new Vector3Int(4, 6, 0));

            // 8. Interactive Devices & Tall Props Root
            GameObject propsRoot = new GameObject("DevicesAndProps");

            // 3-Layer Depth-Sorted Security Door D1 at (6,6) (NW-SE Axis)
            IsometricDoorShowcase doorD1 = CreateLayeredDoor(
                propsRoot.transform, groundMap, catalog, playerGo.transform,
                "Door_D1_NWSE", new Vector3Int(6, 6, 0), isNeswAxis: false);

            // Core Gameplay Devices
            SpriteRenderer controllerSr = CreateWorldSprite(propsRoot.transform, groundMap, "SecurityController_A1", new Vector3Int(2, 12, 0), catalog.Controllers[1], catalog.Shadows[1], addCollider: true);
            SpriteRenderer gatewaySr = CreateWorldSprite(propsRoot.transform, groundMap, "NetworkGateway_G1", new Vector3Int(4, 12, 0), catalog.Gateways[1], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "MaintenanceTerminal_M1", new Vector3Int(1, 9, 0), catalog.MaintenanceTerminals[5], catalog.Shadows[1], addCollider: true);
            SpriteRenderer relaySr = CreateWorldSprite(propsRoot.transform, groundMap, "NetworkRelay_J1", new Vector3Int(9, 3, 0), catalog.Relays[0], catalog.Shadows[1], addCollider: true);
            SpriteRenderer cameraSr = CreateWorldSprite(propsRoot.transform, groundMap, "Camera_C1_ReadOnly", new Vector3Int(14, 12, 0), catalog.Cameras[2], null, addCollider: false);
            IsometricCameraVisionBuilder.Attach(cameraSr, compositeCollider, playerGo.transform);
            SpriteRenderer riserSr = CreateWorldSprite(propsRoot.transform, groundMap, "Camera_C1_WallRiser", new Vector3Int(14, 12, 0), catalog.ConduitExtras[4], null, addCollider: false, sortingOrder: -2);
            SpriteRenderer dataSr = CreateWorldSprite(propsRoot.transform, groundMap, "DataTerminal_T1", new Vector3Int(14, 8, 0), catalog.DataTerminals[4], catalog.Shadows[1], addCollider: true);
            SpriteRenderer exitSr = CreateWorldSprite(propsRoot.transform, groundMap, "ExitCheckpoint", new Vector3Int(15, 2, 0), catalog.ExitCheckpoints[0], null, addCollider: false);

            // Cut Isolator at (10,3) (toggled ON when Relay J1 disconnects)
            SpriteRenderer cutSr = CreateWorldSprite(propsRoot.transform, groundMap, "Conduit_CutIsolator", new Vector3Int(10, 3, 0), catalog.ConduitExtras[0], null, addCollider: false);
            cutSr.gameObject.SetActive(false);

            // Control & Maintenance Room Props
            CreateWorldSprite(propsRoot.transform, groundMap, "JunctionBox_01", new Vector3Int(1, 11, 0), catalog.Props[6], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_01", new Vector3Int(1, 4, 0), catalog.Props[4], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_02", new Vector3Int(1, 3, 0), catalog.Props[4], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "CableCrate_01", new Vector3Int(4, 2, 0), catalog.Props[7], catalog.Shadows[1], addCollider: true);

            // West Server Bay & Safe Alcove Props (2-tile maintenance aisle between rows)
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_01", new Vector3Int(7, 12, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_02", new Vector3Int(8, 12, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_03_Alert", new Vector3Int(9, 12, 0), catalog.Props[2], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_04", new Vector3Int(8, 9, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_05", new Vector3Int(9, 9, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "CableCrate_02", new Vector3Int(10, 9, 0), catalog.Props[7], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "CableCrate_03", new Vector3Int(7, 1, 0), catalog.Props[7], catalog.Shadows[1], addCollider: true);

            // Monitored Core Data Hall & East Perimeter Props
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_06", new Vector3Int(12, 12, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_07", new Vector3Int(16, 11, 0), catalog.Props[1], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_08", new Vector3Int(16, 10, 0), catalog.Props[1], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_09_Offline", new Vector3Int(16, 8, 0), catalog.Props[3], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_03", new Vector3Int(16, 6, 0), catalog.Props[5], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "JunctionBox_02", new Vector3Int(16, 4, 0), catalog.Props[6], catalog.Shadows[1], addCollider: true);

            // Animated Red Alarm Pulse along live conduit path
            IsometricPulseAnimator pulseAnim = CreateAlarmPulse(propsRoot.transform, conduitMap, catalog);

            // Wire Interactive Relay J1 Showcase Controller
            IsometricRelayShowcase relayCtrl = relaySr.gameObject.AddComponent<IsometricRelayShowcase>();
            SerializedObject soRelay = new SerializedObject(relayCtrl);
            soRelay.FindProperty("catalog").objectReferenceValue = catalog;
            soRelay.FindProperty("isConnected").boolValue = true;
            soRelay.FindProperty("facingSE").boolValue = true;
            soRelay.FindProperty("interactRadius").floatValue = RelayInteractRadius;
            soRelay.FindProperty("playerTransform").objectReferenceValue = playerGo.transform;
            soRelay.FindProperty("relayRenderer").objectReferenceValue = relaySr;
            soRelay.FindProperty("doorD1").objectReferenceValue = doorD1;
            soRelay.FindProperty("cameraC1Renderer").objectReferenceValue = cameraSr;
            soRelay.FindProperty("controllerRenderer").objectReferenceValue = controllerSr;
            soRelay.FindProperty("gatewayRenderer").objectReferenceValue = gatewaySr;
            soRelay.FindProperty("dataTerminalRenderer").objectReferenceValue = dataSr;
            soRelay.FindProperty("exitRenderer").objectReferenceValue = exitSr;
            soRelay.FindProperty("cameraRiserRenderer").objectReferenceValue = riserSr;
            soRelay.FindProperty("cutIsolatorObject").objectReferenceValue = cutSr.gameObject;
            soRelay.FindProperty("alarmPulse").objectReferenceValue = pulseAnim;
            soRelay.FindProperty("conduitTilemap").objectReferenceValue = conduitMap;

            SerializedProperty cellsProp = soRelay.FindProperty("downstreamCells");
            cellsProp.arraySize = downstreamCells.Length;
            SerializedProperty masksProp = soRelay.FindProperty("downstreamMasks");
            masksProp.arraySize = downstreamMasks.Length;
            for (int i = 0; i < downstreamCells.Length; i++)
            {
                cellsProp.GetArrayElementAtIndex(i).vector3IntValue = downstreamCells[i];
                masksProp.GetArrayElementAtIndex(i).intValue = downstreamMasks[i];
            }
            soRelay.ApplyModifiedPropertiesWithoutUndo();

            // 9. Main Camera (Orthographic + Smooth Immersive Follow)
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Vector3 pSpawn = playerGo.transform.position;
            cameraGo.transform.position = new Vector3(pSpawn.x, pSpawn.y + 0.15f, -10f);

            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CameraOrthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.094f, 0.114f, 0.145f, 1f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<UniversalAdditionalCameraData>();

            IsometricCameraFollow camFollow = cameraGo.AddComponent<IsometricCameraFollow>();
            SerializedObject soCam = new SerializedObject(camFollow);
            soCam.FindProperty("target").objectReferenceValue = playerGo.transform;
            soCam.FindProperty("offset").vector3Value = new Vector3(0f, 0.15f, -10f);
            soCam.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, SceneAssetPath);
        }

        private static void PaintFloor(Tilemap groundMap, IsometricArtCatalog catalog)
        {
            for (int y = 0; y < MapHeight; y++)
            {
                for (int x = 0; x < MapWidth; x++)
                {
                    int flIdx = ((x + y) % 3 == 0) ? 1 : 0;

                    // Safe Alcove around Relay J1
                    if (x >= 8 && x <= 10 && y >= 2 && y <= 4)
                    {
                        flIdx = 2;
                    }
                    // Monitored Core Data Hall
                    else if (x >= 12 && x <= 15 && y >= 5 && y <= 11)
                    {
                        flIdx = 3;
                    }

                    // Caution borders framing monitored zone entrance
                    if (x == 12 && y >= 6 && y <= 8)
                    {
                        flIdx = 7; // Caution NW-SE
                    }
                    else if ((x == 13 || x == 14) && y == 5)
                    {
                        flIdx = 6; // Caution NE-SW
                    }

                    // Industrial floor details: vents & access hatches
                    if ((x == 4 && y == 9) || (x == 3 && y == 4) ||
                        (x == 8 && y == 11) || (x == 10 && y == 11) ||
                        (x == 13 && y == 10) || (x == 15 && y == 7))
                    {
                        flIdx = 4; // Vent Grate
                    }
                    else if ((x == 2 && y == 6) || (x == 12 && y == 2))
                    {
                        flIdx = 5; // Access Hatch
                    }

                    groundMap.SetTile(new Vector3Int(x, y, 0), catalog.FloorTiles[flIdx]);
                }
            }
        }

        private static void BuildConduits(
            Tilemap conduitMap, IsometricArtCatalog catalog,
            out Vector3Int[] downstreamCells, out int[] downstreamMasks)
        {
            // Upstream always-online network:
            // Controller(2,12) <-> Gateway(4,12) -> down x=4 to (4,3) -> east y=3 to Relay J1(9,3)
            // plus branch from (4,9) west to MaintenanceTerminal M1(1,9)
            Dictionary<Vector2Int, int> upstream = new Dictionary<Vector2Int, int>();
            AddConduitPath(upstream, new[]
            {
                new Vector2Int(2, 12),
                new Vector2Int(4, 12),
                new Vector2Int(4, 3),
                new Vector2Int(9, 3)
            });
            AddConduitPath(upstream, new[]
            {
                new Vector2Int(4, 9),
                new Vector2Int(1, 9)
            });

            // Relay J1(9,3) also visually tees north (+Y) and east (+X) into the switchable downstream lines
            AddMask(upstream, new Vector2Int(9, 3), MaskNW | MaskNE);

            foreach (KeyValuePair<Vector2Int, int> kv in upstream)
            {
                SetConduit(conduitMap, catalog.ConduitOnlineTiles, kv.Key.x, kv.Key.y, kv.Value);
            }

            // Downstream switchable network (toggled live by Relay J1):
            // Branch A: Relay J1(9,3) -> north to (9,6) -> west to Door D1(6,6)
            // Branch B: Relay J1(9,3) -> east through Cut Isolator(10,3) to (14,3) -> north up x=14 through DataTerminal(14,8) to Camera C1(14,12)
            Dictionary<Vector2Int, int> downstream = new Dictionary<Vector2Int, int>();
            AddConduitPath(downstream, new[]
            {
                new Vector2Int(9, 3),
                new Vector2Int(9, 6),
                new Vector2Int(6, 6)
            });
            AddConduitPath(downstream, new[]
            {
                new Vector2Int(9, 3),
                new Vector2Int(14, 3),
                new Vector2Int(14, 12)
            });
            // Keep Relay J1 cell (9,3) in the always-online upstream set
            downstream.Remove(new Vector2Int(9, 3));

            downstreamCells = new Vector3Int[downstream.Count];
            downstreamMasks = new int[downstream.Count];
            int idx = 0;
            foreach (KeyValuePair<Vector2Int, int> kv in downstream)
            {
                Vector3Int cell = new Vector3Int(kv.Key.x, kv.Key.y, 0);
                downstreamCells[idx] = cell;
                downstreamMasks[idx] = kv.Value;
                SetConduit(conduitMap, catalog.ConduitOnlineTiles, kv.Key.x, kv.Key.y, kv.Value);
                idx++;
            }
        }

        private static void AddConduitPath(Dictionary<Vector2Int, int> map, Vector2Int[] corners)
        {
            for (int i = 0; i < corners.Length - 1; i++)
            {
                Vector2Int cur = corners[i];
                Vector2Int dst = corners[i + 1];
                int stepX = Math.Sign(dst.x - cur.x);
                int stepY = Math.Sign(dst.y - cur.y);
                if (stepX != 0 && stepY != 0)
                {
                    throw new InvalidOperationException("Conduit segments must be axis-aligned.");
                }

                while (cur != dst)
                {
                    Vector2Int next = new Vector2Int(cur.x + stepX, cur.y + stepY);
                    if (stepX > 0)
                    {
                        AddMask(map, cur, MaskNE);
                        AddMask(map, next, MaskSW);
                    }
                    else if (stepX < 0)
                    {
                        AddMask(map, cur, MaskSW);
                        AddMask(map, next, MaskNE);
                    }
                    else if (stepY > 0)
                    {
                        AddMask(map, cur, MaskNW);
                        AddMask(map, next, MaskSE);
                    }
                    else if (stepY < 0)
                    {
                        AddMask(map, cur, MaskSE);
                        AddMask(map, next, MaskNW);
                    }
                    cur = next;
                }
            }
        }

        private static void AddMask(Dictionary<Vector2Int, int> map, Vector2Int cell, int bit)
        {
            if (map.TryGetValue(cell, out int existing))
            {
                map[cell] = existing | bit;
            }
            else
            {
                map[cell] = bit;
            }
        }

        private static void PaintDecals(Tilemap decalMap, IsometricArtCatalog catalog)
        {
            decalMap.SetTile(new Vector3Int(2, 9, 0), catalog.DecalTiles[5]);   // Maintenance Zone in front of M1
            decalMap.SetTile(new Vector3Int(2, 4, 0), catalog.DecalTiles[8]);   // Power Socket near Power Cabinets
            decalMap.SetTile(new Vector3Int(2, 1, 0), catalog.DecalTiles[6]);   // Robot Dock
            decalMap.SetTile(new Vector3Int(5, 6, 0), catalog.DecalTiles[0]);   // NE Arrow approaching Door D1
            decalMap.SetTile(new Vector3Int(7, 6, 0), catalog.DecalTiles[0]);   // NE Arrow exiting Door D1
            decalMap.SetTile(new Vector3Int(9, 3, 0), catalog.DecalTiles[10]);  // Safe Alcove Frame at Relay J1
            decalMap.SetTile(new Vector3Int(13, 8, 0), catalog.DecalTiles[4]);  // Hazard Stripe near DataTerminal
            decalMap.SetTile(new Vector3Int(14, 2, 0), catalog.DecalTiles[7]);  // Checkpoint before Exit
            decalMap.SetTile(new Vector3Int(15, 2, 0), catalog.DecalTiles[11]); // Exit Chevron
        }

        private static void PaintWalls(Tilemap wallMap, IsometricArtCatalog catalog)
        {
            int maxX = MapWidth - 1;  // 17
            int maxY = MapHeight - 1; // 13

            // Back Perimeter Full Walls (North y = 13, West x = 0, East x = 17)
            wallMap.SetTile(new Vector3Int(maxX, maxY, 0), catalog.WallFullTiles[3]); // Corner N
            for (int x = 1; x < maxX; x++)
            {
                Tile t = (x == 2 || x == 10 || x == 15)
                    ? catalog.WallDetailTiles[4] // Service Panel NE-SW
                    : catalog.WallFullTiles[1];  // Straight NE-SW
                wallMap.SetTile(new Vector3Int(x, maxY, 0), t);
            }

            wallMap.SetTile(new Vector3Int(0, maxY, 0), catalog.WallFullTiles[5]); // Corner W
            for (int y = 2; y < maxY; y++)
            {
                Tile t = (y == 5 || y == 9)
                    ? catalog.WallDetailTiles[5] // Service Panel NW-SE
                    : catalog.WallFullTiles[2];  // Straight NW-SE
                wallMap.SetTile(new Vector3Int(0, y, 0), t);
            }
            wallMap.SetTile(new Vector3Int(0, 1, 0), catalog.WallDetailTiles[3]); // End SE Bumper

            for (int y = 4; y < maxY; y++)
            {
                Tile t = (y == 7 || y == 10)
                    ? catalog.WallDetailTiles[5] // Service Panel NW-SE
                    : catalog.WallFullTiles[2];  // East Wall NW-SE
                wallMap.SetTile(new Vector3Int(maxX, y, 0), t);
            }
            wallMap.SetTile(new Vector3Int(maxX, 3, 0), catalog.WallDetailTiles[3]); // End SE Bumper

            // Interior Divider Wall 1 along x = 6 (seals Control Room; Door D1 gap at (6,6))
            wallMap.SetTile(new Vector3Int(6, maxY, 0), catalog.WallFullTiles[9]); // T-SE
            for (int y = 7; y < maxY; y++)
            {
                Tile t = (y == 10) ? catalog.WallDetailTiles[5] : catalog.WallFullTiles[2];
                wallMap.SetTile(new Vector3Int(6, y, 0), t);
            }
            wallMap.SetTile(new Vector3Int(6, 5, 0), catalog.WallFullTiles[2]);
            wallMap.SetTile(new Vector3Int(6, 4, 0), catalog.WallLowTiles[2]);
            wallMap.SetTile(new Vector3Int(6, 3, 0), catalog.WallLowTiles[2]);
            wallMap.SetTile(new Vector3Int(6, 2, 0), catalog.WallLowTiles[2]);
            wallMap.SetTile(new Vector3Int(6, 1, 0), catalog.WallLowTiles[2]);
            wallMap.SetTile(new Vector3Int(6, 0, 0), catalog.WallLowTiles[0]); // Low Pillar at cutaway edge

            // Interior Partition 2: L-shaped Low Glass / Steel Cover shielding Safe Alcove from Camera C1
            wallMap.SetTile(new Vector3Int(9, 5, 0), catalog.WallLowTiles[0]);     // Low Pillar
            wallMap.SetTile(new Vector3Int(10, 5, 0), catalog.WallDetailTiles[6]); // Low Glass NE-SW
            wallMap.SetTile(new Vector3Int(11, 5, 0), catalog.WallLowTiles[3]);    // Low Corner N (-X and -Y)
            wallMap.SetTile(new Vector3Int(11, 4, 0), catalog.WallDetailTiles[7]); // Low Glass NW-SE
            wallMap.SetTile(new Vector3Int(11, 3, 0), catalog.WallLowTiles[2]);    // Low Straight NW-SE
            wallMap.SetTile(new Vector3Int(11, 2, 0), catalog.WallLowTiles[0]);    // Low Pillar

            // Interior Partition 3: Mid-Hall Glass Cover separating West Server Bay from Monitored Hall
            wallMap.SetTile(new Vector3Int(11, 10, 0), catalog.WallDetailTiles[7]); // Low Glass NW-SE
            wallMap.SetTile(new Vector3Int(11, 9, 0), catalog.WallLowTiles[2]);     // Low Straight NW-SE
            wallMap.SetTile(new Vector3Int(11, 8, 0), catalog.WallLowTiles[0]);     // Low Pillar

            // Foreground Pillar in Control Room for depth-sorting showcase
            wallMap.SetTile(new Vector3Int(3, 1, 0), catalog.WallLowTiles[0]);
        }

        private static void CreateMapBoundary(Transform gridParent, Tilemap groundMap)
        {
            GameObject boundaryGo = new GameObject("MapBoundary");
            boundaryGo.transform.SetParent(gridParent, false);

            Vector3 south = groundMap.CellToWorld(new Vector3Int(0, 0, 0));
            Vector3 east = groundMap.CellToWorld(new Vector3Int(MapWidth, 0, 0));
            Vector3 north = groundMap.CellToWorld(new Vector3Int(MapWidth, MapHeight, 0));
            Vector3 west = groundMap.CellToWorld(new Vector3Int(0, MapHeight, 0));

            EdgeCollider2D edge = boundaryGo.AddComponent<EdgeCollider2D>();
            edge.points = new[]
            {
                new Vector2(south.x, south.y),
                new Vector2(east.x, east.y),
                new Vector2(north.x, north.y),
                new Vector2(west.x, west.y),
                new Vector2(south.x, south.y)
            };
        }

        private static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder, TilemapRenderer.Mode mode)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Tilemap tm = go.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            TilemapRenderer r = go.AddComponent<TilemapRenderer>();
            r.sortingLayerName = "Default";
            r.sortingOrder = sortingOrder;
            r.sortOrder = TilemapRenderer.SortOrder.TopRight;
            r.mode = mode;
            return tm;
        }

        private static void SetConduit(Tilemap tm, Tile[] palette, int x, int y, int mask)
        {
            tm.SetTile(new Vector3Int(x, y, 0), palette[Mathf.Clamp(mask, 0, 15)]);
        }

        private static GameObject CreatePlayer(Tilemap tilemap, IsometricArtCatalog catalog, Vector3Int spawnCell)
        {
            Vector3 spawn = tilemap.GetCellCenterWorld(spawnCell);
            GameObject playerGo = new GameObject("Player");
            playerGo.transform.position = new Vector3(spawn.x, spawn.y, 0f);
            playerGo.transform.localScale = new Vector3(PlayerRealisticScale, PlayerRealisticScale, 1f);

            SpriteRenderer playerRenderer = playerGo.AddComponent<SpriteRenderer>();
            playerRenderer.sprite = LoadPlayerDefaultSprite();
            playerRenderer.sortingLayerName = "Default";
            playerRenderer.sortingOrder = 0;
            playerRenderer.spriteSortPoint = SpriteSortPoint.Pivot;

            RuntimeAnimatorController playerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PlayerControllerPath);
            if (playerController != null)
            {
                Animator animator = playerGo.AddComponent<Animator>();
                animator.runtimeAnimatorController = playerController;
            }

            Rigidbody2D playerBody = playerGo.AddComponent<Rigidbody2D>();
            playerBody.bodyType = RigidbodyType2D.Dynamic;
            playerBody.gravityScale = 0f;
            playerBody.constraints = RigidbodyConstraints2D.FreezeRotation;
            playerBody.interpolation = RigidbodyInterpolation2D.Interpolate;
            playerBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Local radius 0.18 * 0.55 scale ~= 0.10 world units (realistic foot/shoulder footprint on ~1.45m tile)
            CircleCollider2D footCollider = playerGo.AddComponent<CircleCollider2D>();
            footCollider.radius = 0.18f;
            footCollider.offset = new Vector2(0f, 0.08f);

            IsometricPlayerController ctrl = playerGo.AddComponent<IsometricPlayerController>();
            SerializedObject soCtrl = new SerializedObject(ctrl);
            soCtrl.FindProperty("moveSpeed").floatValue = PlayerMoveSpeed;
            soCtrl.FindProperty("spriteRenderer").objectReferenceValue = playerRenderer;
            soCtrl.FindProperty("animator").objectReferenceValue = playerGo.GetComponent<Animator>();
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            GameObject shadowGo = new GameObject("ContactShadow");
            shadowGo.transform.SetParent(playerGo.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadowGo.transform.localScale = new Vector3(0.90f, 0.90f, 1f);
            SpriteRenderer shadowSr = shadowGo.AddComponent<SpriteRenderer>();
            shadowSr.sprite = catalog.Shadows[0];
            shadowSr.sortingLayerName = "Default";
            shadowSr.sortingOrder = -1;
            shadowSr.spriteSortPoint = SpriteSortPoint.Pivot;

            return playerGo;
        }

        private static IsometricDoorShowcase CreateLayeredDoor(
            Transform parent, Tilemap tilemap, IsometricArtCatalog catalog, Transform playerTransform,
            string name, Vector3Int cell, bool isNeswAxis)
        {
            Vector3 center = tilemap.GetCellCenterWorld(cell);
            GameObject doorGo = new GameObject(name);
            doorGo.transform.SetParent(parent, false);
            doorGo.transform.position = new Vector3(center.x, center.y, 0f);

            // 与 IsometricArtV3Importer 的三层补偿枢轴严格配对（+0.11 / -0.08 / -0.12），
            // 实现 0.000px 贴图位移，同时让远侧门框、门板与过梁、近侧门框独立参与 Y 轴深度排序。
            SpriteRenderer backSr = CreateDoorLayerChild(doorGo.transform, "Layer0_BackFrame", IsometricArtV3Importer.DoorBackFrameLocalY);
            SpriteRenderer panelSr = CreateDoorLayerChild(doorGo.transform, "Layer1_SlidingPanels", IsometricArtV3Importer.DoorPanelsLocalY);
            SpriteRenderer frontSr = CreateDoorLayerChild(doorGo.transform, "Layer2_FrontJamb", IsometricArtV3Importer.DoorFrontJambLocalY);

            // 与门洞净空精确对齐的常驻两侧门框碰撞（全开时仍防止角色穿进门柱）
            GameObject jambColGo = new GameObject("DoorJambColliders");
            jambColGo.transform.SetParent(doorGo.transform, false);
            PolygonCollider2D jambCol = jambColGo.AddComponent<PolygonCollider2D>();
            jambCol.pathCount = 2;
            if (isNeswAxis)
            {
                jambCol.SetPath(0, BuildIsoQuad(0.00f, 0.14f, 0.14f, 0.86f)); // 近侧 SW 门柱
                jambCol.SetPath(1, BuildIsoQuad(0.86f, 1.00f, 0.14f, 0.86f)); // 远侧 NE 门柱
            }
            else
            {
                jambCol.SetPath(0, BuildIsoQuad(0.14f, 0.86f, 0.00f, 0.14f)); // 近侧 SE 门柱
                jambCol.SetPath(1, BuildIsoQuad(0.14f, 0.86f, 0.86f, 1.00f)); // 远侧 NW 门柱
            }

            // 可切换的门洞封堵碰撞（全开禁用通行，关闭/半开/锁定启用阻挡，与两侧门柱微搭接杜绝缝隙）
            PolygonCollider2D doorCol = doorGo.AddComponent<PolygonCollider2D>();
            doorCol.points = isNeswAxis
                ? BuildIsoQuad(0.12f, 0.88f, 0.14f, 0.86f)
                : BuildIsoQuad(0.14f, 0.86f, 0.12f, 0.88f);

            IsometricDoorShowcase doorCtrl = doorGo.AddComponent<IsometricDoorShowcase>();
            SerializedObject soDoor = new SerializedObject(doorCtrl);
            soDoor.FindProperty("catalog").objectReferenceValue = catalog;
            soDoor.FindProperty("isNeswAxis").boolValue = isNeswAxis;
            soDoor.FindProperty("state").intValue = IsometricDoorShowcase.StateOpen;
            soDoor.FindProperty("interactRadius").floatValue = DoorInteractRadius;
            soDoor.FindProperty("backFrameRenderer").objectReferenceValue = backSr;
            soDoor.FindProperty("panelsRenderer").objectReferenceValue = panelSr;
            soDoor.FindProperty("frontJambRenderer").objectReferenceValue = frontSr;
            soDoor.FindProperty("blockingCollider").objectReferenceValue = doorCol;
            soDoor.FindProperty("playerTransform").objectReferenceValue = playerTransform;
            soDoor.ApplyModifiedPropertiesWithoutUndo();
            doorCtrl.ApplyVisuals();

            return doorCtrl;
        }

        private static SpriteRenderer CreateDoorLayerChild(Transform parent, string name, float localY)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 0;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;
            return sr;
        }

        /// <summary>
        /// 将单格 2:1 等距局部坐标 (a∈[0,1] 沿 NE, b∈[0,1] 沿 NW) 转为相对格子中心 (0.5, 0.5) 的本地四边形顶点。
        /// </summary>
        private static Vector2[] BuildIsoQuad(float a0, float a1, float b0, float b1)
        {
            return new[]
            {
                IsoToLocal(a1, b1),
                IsoToLocal(a1, b0),
                IsoToLocal(a0, b0),
                IsoToLocal(a0, b1)
            };
        }

        private static Vector2 IsoToLocal(float a, float b)
        {
            return new Vector2((a - b) * 0.5f, (a + b - 1f) * 0.25f);
        }

        private static SpriteRenderer CreateWorldSprite(
            Transform parent, Tilemap tilemap, string name, Vector3Int cell,
            Sprite sprite, Sprite shadowSprite, bool addCollider, float yOffset = 0f, int sortingOrder = 0)
        {
            Vector3 center = tilemap.GetCellCenterWorld(cell);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, center.y + yOffset, 0f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerName = "Default";
            sr.sortingOrder = sortingOrder;
            sr.spriteSortPoint = SpriteSortPoint.Pivot;

            if (addCollider)
            {
                PolygonCollider2D col = go.AddComponent<PolygonCollider2D>();
                col.points = new[]
                {
                    new Vector2(-0.34f, 0f),
                    new Vector2(0f, 0.17f),
                    new Vector2(0.34f, 0f),
                    new Vector2(0f, -0.17f)
                };
            }

            if (shadowSprite != null)
            {
                GameObject shGo = new GameObject("ContactShadow");
                shGo.transform.SetParent(go.transform, false);
                shGo.transform.localPosition = Vector3.zero;
                SpriteRenderer shSr = shGo.AddComponent<SpriteRenderer>();
                shSr.sprite = shadowSprite;
                shSr.sortingLayerName = "Default";
                shSr.sortingOrder = -1;
                shSr.spriteSortPoint = SpriteSortPoint.Pivot;
            }

            return sr;
        }

        private static IsometricPulseAnimator CreateAlarmPulse(Transform parent, Tilemap conduitMap, IsometricArtCatalog catalog)
        {
            GameObject go = new GameObject("AlarmSignalPulse");
            go.transform.SetParent(parent, false);
            Vector3[] path =
            {
                FlatCellCenter(conduitMap, 14, 12),
                FlatCellCenter(conduitMap, 14, 3),
                FlatCellCenter(conduitMap, 9, 3),
                FlatCellCenter(conduitMap, 4, 3),
                FlatCellCenter(conduitMap, 4, 12),
                FlatCellCenter(conduitMap, 2, 12)
            };
            go.transform.position = path[0];

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = catalog.SignalPulseFrames[1];
            sr.sortingLayerName = "Default";
            sr.sortingOrder = -6; // Above conduits (-8) & decals (-7), below walls/characters (0)
            sr.spriteSortPoint = SpriteSortPoint.Center;

            IsometricPulseAnimator anim = go.AddComponent<IsometricPulseAnimator>();
            SerializedObject so = new SerializedObject(anim);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("speed").floatValue = 2.2f;
            so.FindProperty("isActive").boolValue = true;
            SerializedProperty wp = so.FindProperty("waypoints");
            wp.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++)
            {
                wp.GetArrayElementAtIndex(i).vector3Value = path[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return anim;
        }

        private static Vector3 FlatCellCenter(Tilemap tilemap, int x, int y)
        {
            Vector3 c = tilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));
            return new Vector3(c.x, c.y, 0f);
        }

        private static Sprite LoadPlayerDefaultSprite()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(PlayerWalkSheetPath);
            Sprite firstSprite = null;
            foreach (UnityEngine.Object asset in assets)
            {
                if (asset is Sprite sprite)
                {
                    if (firstSprite == null) firstSprite = sprite;
                    if (sprite.name == "Walk_Down_0") return sprite;
                }
            }

            if (firstSprite == null)
            {
                throw new InvalidOperationException("No Sprite found in " + PlayerWalkSheetPath);
            }
            return firstSprite;
        }
    }
}
