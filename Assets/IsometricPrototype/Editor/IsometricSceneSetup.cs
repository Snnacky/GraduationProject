using System;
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

        [MenuItem("Tools/Setup Isometric 2.5D Scene")]
        public static void SetupScene()
        {
            EnsureDirectories();
            ConfigureTransparencySorting();

            IsometricArtV3Importer.ImportAll();
            BuildAndSaveScene();

            AssetDatabase.SaveAssets();
            Debug.Log("[IsometricSceneSetup] Isometric 2.5D V3 showcase scene built: " + SceneAssetPath);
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

            // 3. GroundTilemap (Order = -10, Mode = Chunk)
            Tilemap groundMap = CreateTilemap(gridGo.transform, "GroundTilemap", -10, TilemapRenderer.Mode.Chunk);
            for (int y = 0; y <= 6; y++)
            {
                for (int x = 0; x <= 8; x++)
                {
                    int flIdx = ((x + y) % 3 == 0) ? 1 : 0;
                    if (x >= 4 && x <= 5 && y >= 1 && y <= 2) flIdx = 2;      // Safe Alcove
                    else if (x >= 6 && x <= 7 && y >= 2 && y <= 5) flIdx = 3; // Monitored Zone
                    else if ((x == 2 && y == 2) || (x == 5 && y == 4)) flIdx = 4; // Vent Grates
                    else if (x == 1 && y == 3) flIdx = 5;                     // Access Hatch
                    else if (x == 5 && y == 3) flIdx = 7;                     // Caution Border NW-SE

                    groundMap.SetTile(new Vector3Int(x, y, 0), catalog.FloorTiles[flIdx]);
                }
            }

            // 4. ConduitTilemap (Order = -8, Mode = Chunk)
            Tilemap conduitMap = CreateTilemap(gridGo.transform, "ConduitTilemap", -8, TilemapRenderer.Mode.Chunk);
            // Upstream always-online branch: Controller(1,5) <-> Gateway(2,5) <-> Relay J1(4,2)
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 1, 5, 1 | 2);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 2, 5, 4 | 2);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 2, 4, 8 | 2);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 2, 3, 8 | 2);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 2, 2, 8 | 1);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 3, 2, 4 | 1);
            SetConduit(conduitMap, catalog.ConduitOnlineTiles, 4, 2, 4 | 1 | 8);

            // Downstream switchable branch (controlled live by Relay J1)
            Vector3Int[] downstreamCells =
            {
                new Vector3Int(4, 3, 0),
                new Vector3Int(3, 3, 0),
                new Vector3Int(5, 2, 0),
                new Vector3Int(6, 2, 0),
                new Vector3Int(7, 2, 0),
                new Vector3Int(7, 3, 0),
                new Vector3Int(7, 4, 0),
                new Vector3Int(7, 5, 0)
            };
            int[] downstreamMasks = { 2 | 4, 1, 4 | 1, 4 | 1, 4 | 8, 2 | 8, 2 | 8, 2 };
            for (int i = 0; i < downstreamCells.Length; i++)
            {
                conduitMap.SetTile(downstreamCells[i], catalog.ConduitOnlineTiles[downstreamMasks[i]]);
            }

            // 5. DecalTilemap (Order = -7, Mode = Chunk)
            Tilemap decalMap = CreateTilemap(gridGo.transform, "DecalTilemap", -7, TilemapRenderer.Mode.Chunk);
            decalMap.SetTile(new Vector3Int(1, 4, 0), catalog.DecalTiles[5]);  // Maintenance Zone
            decalMap.SetTile(new Vector3Int(4, 2, 0), catalog.DecalTiles[10]); // Safe Alcove Frame
            decalMap.SetTile(new Vector3Int(3, 3, 0), catalog.DecalTiles[0]);  // NE Arrow at Door D1
            decalMap.SetTile(new Vector3Int(7, 1, 0), catalog.DecalTiles[11]); // Exit Chevron

            // 6. WallTilemap (Order = 0, Mode = Individual + Merged Composite Physics)
            Tilemap wallMap = CreateTilemap(gridGo.transform, "WallTilemap", 0, TilemapRenderer.Mode.Individual);
            Rigidbody2D wallBody = wallMap.gameObject.AddComponent<Rigidbody2D>();
            wallBody.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D wallCollider = wallMap.gameObject.AddComponent<TilemapCollider2D>();
            wallCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            CompositeCollider2D compositeCollider = wallMap.gameObject.AddComponent<CompositeCollider2D>();
            compositeCollider.geometryType = CompositeCollider2D.GeometryType.Polygons;

            // Back Perimeter Full Walls
            wallMap.SetTile(new Vector3Int(8, 6, 0), catalog.WallFullTiles[3]); // Corner N
            for (int x = 1; x <= 7; x++)
            {
                Tile t = (x == 2 || x == 6) ? catalog.WallDetailTiles[4] : catalog.WallFullTiles[1]; // Service Panel or Straight NE-SW
                wallMap.SetTile(new Vector3Int(x, 6, 0), t);
            }
            wallMap.SetTile(new Vector3Int(0, 6, 0), catalog.WallFullTiles[5]); // Corner W
            for (int y = 2; y <= 5; y++)
            {
                Tile t = (y == 4) ? catalog.WallDetailTiles[5] : catalog.WallFullTiles[2]; // Service Panel or Straight NW-SE
                wallMap.SetTile(new Vector3Int(0, y, 0), t);
            }
            wallMap.SetTile(new Vector3Int(0, 1, 0), catalog.WallDetailTiles[3]); // End SE Bumper

            for (int y = 3; y <= 5; y++)
            {
                wallMap.SetTile(new Vector3Int(8, y, 0), catalog.WallFullTiles[2]); // East Wall
            }
            wallMap.SetTile(new Vector3Int(8, 2, 0), catalog.WallDetailTiles[3]); // End SE Bumper

            // Interior Divider Wall along x = 3 (with Door D1 gap at (3,3))
            wallMap.SetTile(new Vector3Int(3, 6, 0), catalog.WallFullTiles[9]); // T-SE
            wallMap.SetTile(new Vector3Int(3, 5, 0), catalog.WallFullTiles[2]);
            wallMap.SetTile(new Vector3Int(3, 4, 0), catalog.WallFullTiles[2]);
            wallMap.SetTile(new Vector3Int(3, 2, 0), catalog.WallLowTiles[2]);  // Low wall next to Safe Alcove
            wallMap.SetTile(new Vector3Int(3, 1, 0), catalog.WallLowTiles[0]);  // Low Pillar

            // Low cover wall shielding Safe Alcove from Camera C1
            wallMap.SetTile(new Vector3Int(5, 4, 0), catalog.WallDetailTiles[7]); // Low Glass NW-SE
            wallMap.SetTile(new Vector3Int(5, 3, 0), catalog.WallLowTiles[1]);    // Low NE-SW
            wallMap.SetTile(new Vector3Int(1, 1, 0), catalog.WallLowTiles[0]);    // Foreground Pillar for occlusion test

            groundMap.RefreshAllTiles();
            conduitMap.RefreshAllTiles();
            decalMap.RefreshAllTiles();
            wallMap.RefreshAllTiles();
            wallCollider.ProcessTilemapChanges();
            compositeCollider.GenerateGeometry();

            // 7. Player + Contact Shadow (spawns in start room approaching Door D1)
            // IMPORTANT: Always use Tilemap.GetCellCenterWorld (tileAnchor Z=0), NOT Grid.GetCellCenterWorld
            // (which adds Z=+0.5 and shifts Y upward by +0.125 units / 32px in Isometric Z as Y!).
            GameObject playerGo = CreatePlayer(groundMap, catalog, new Vector3Int(2, 3, 0));

            // 8. Interactive Devices & Tall Props Root
            GameObject propsRoot = new GameObject("DevicesAndProps");

            // 3-Layer Depth-Sorted Security Door D1 at (3,3) (NW-SE Axis)
            IsometricDoorShowcase doorD1 = CreateLayeredDoor(
                propsRoot.transform, groundMap, catalog, playerGo.transform,
                "Door_D1_NWSE", new Vector3Int(3, 3, 0), isNeswAxis: false);

            // Core Gameplay Devices
            SpriteRenderer controllerSr = CreateWorldSprite(propsRoot.transform, groundMap, "SecurityController_A1", new Vector3Int(1, 5, 0), catalog.Controllers[1], catalog.Shadows[1], addCollider: true);
            SpriteRenderer gatewaySr = CreateWorldSprite(propsRoot.transform, groundMap, "NetworkGateway_G1", new Vector3Int(2, 5, 0), catalog.Gateways[1], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "MaintenanceTerminal_M1", new Vector3Int(1, 4, 0), catalog.MaintenanceTerminals[5], catalog.Shadows[1], addCollider: true);
            SpriteRenderer relaySr = CreateWorldSprite(propsRoot.transform, groundMap, "NetworkRelay_J1", new Vector3Int(4, 2, 0), catalog.Relays[0], catalog.Shadows[1], addCollider: true);
            SpriteRenderer cameraSr = CreateWorldSprite(propsRoot.transform, groundMap, "Camera_C1_ReadOnly", new Vector3Int(7, 5, 0), catalog.Cameras[2], null, addCollider: false);
            SpriteRenderer riserSr = CreateWorldSprite(propsRoot.transform, groundMap, "Camera_C1_WallRiser", new Vector3Int(7, 5, 0), catalog.ConduitExtras[4], null, addCollider: false, sortingOrder: -2);
            SpriteRenderer dataSr = CreateWorldSprite(propsRoot.transform, groundMap, "DataTerminal_T1", new Vector3Int(7, 3, 0), catalog.DataTerminals[4], catalog.Shadows[1], addCollider: true);
            SpriteRenderer exitSr = CreateWorldSprite(propsRoot.transform, groundMap, "ExitCheckpoint", new Vector3Int(7, 1, 0), catalog.ExitCheckpoints[0], null, addCollider: false);

            // Cut Isolator at (5,2) (toggled ON when Relay J1 disconnects)
            SpriteRenderer cutSr = CreateWorldSprite(propsRoot.transform, groundMap, "Conduit_CutIsolator", new Vector3Int(5, 2, 0), catalog.ConduitExtras[0], null, addCollider: false);
            cutSr.gameObject.SetActive(false);

            // Tall Industrial Props (256x320, Pivot 0.5, 0.20)
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_01", new Vector3Int(4, 5, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_02", new Vector3Int(5, 5, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_01", new Vector3Int(1, 2, 0), catalog.Props[4], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "CableCrate_01", new Vector3Int(4, 1, 0), catalog.Props[7], catalog.Shadows[1], addCollider: true);

            // Animated Red Alarm Pulse along live conduit path
            IsometricPulseAnimator pulseAnim = CreateAlarmPulse(propsRoot.transform, conduitMap, catalog);

            // Wire Interactive Relay J1 Showcase Controller
            IsometricRelayShowcase relayCtrl = relaySr.gameObject.AddComponent<IsometricRelayShowcase>();
            SerializedObject soRelay = new SerializedObject(relayCtrl);
            soRelay.FindProperty("catalog").objectReferenceValue = catalog;
            soRelay.FindProperty("isConnected").boolValue = true;
            soRelay.FindProperty("facingSE").boolValue = true;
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

            // 9. Main Camera (Orthographic + Smooth Follow)
            GameObject cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Vector3 pSpawn = playerGo.transform.position;
            cameraGo.transform.position = new Vector3(pSpawn.x, pSpawn.y + 0.25f, -10f);

            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 3.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.094f, 0.114f, 0.145f, 1f);
            cameraGo.AddComponent<AudioListener>();
            cameraGo.AddComponent<UniversalAdditionalCameraData>();

            IsometricCameraFollow camFollow = cameraGo.AddComponent<IsometricCameraFollow>();
            SerializedObject soCam = new SerializedObject(camFollow);
            soCam.FindProperty("target").objectReferenceValue = playerGo.transform;
            soCam.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, SceneAssetPath);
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

            CircleCollider2D footCollider = playerGo.AddComponent<CircleCollider2D>();
            footCollider.radius = 0.15f;
            footCollider.offset = new Vector2(0f, 0.05f);

            IsometricPlayerController ctrl = playerGo.AddComponent<IsometricPlayerController>();
            SerializedObject soCtrl = new SerializedObject(ctrl);
            soCtrl.FindProperty("spriteRenderer").objectReferenceValue = playerRenderer;
            soCtrl.FindProperty("animator").objectReferenceValue = playerGo.GetComponent<Animator>();
            soCtrl.ApplyModifiedPropertiesWithoutUndo();

            GameObject shadowGo = new GameObject("ContactShadow");
            shadowGo.transform.SetParent(playerGo.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadowGo.transform.localScale = new Vector3(0.85f, 0.85f, 1f);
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

            // Pair compensated sprite pivots (0.39 / 0.25 / 0.07) with local Y offsets (+0.14 / 0 / -0.18)
            // -> 0.000px visual shift while achieving true bidirectional doorway occlusion!
            SpriteRenderer backSr = CreateDoorLayerChild(doorGo.transform, "Layer0_BackFrame", +0.14f);
            SpriteRenderer panelSr = CreateDoorLayerChild(doorGo.transform, "Layer1_SlidingPanels", 0.00f);
            SpriteRenderer frontSr = CreateDoorLayerChild(doorGo.transform, "Layer2_FrontJamb", -0.18f);

            // Toggleable diamond ground collider (disabled while Door is Open)
            PolygonCollider2D doorCol = doorGo.AddComponent<PolygonCollider2D>();
            doorCol.points = new[]
            {
                new Vector2(-0.36f, 0f),
                new Vector2(0f, 0.18f),
                new Vector2(0.36f, 0f),
                new Vector2(0f, -0.18f)
            };

            IsometricDoorShowcase doorCtrl = doorGo.AddComponent<IsometricDoorShowcase>();
            SerializedObject soDoor = new SerializedObject(doorCtrl);
            soDoor.FindProperty("catalog").objectReferenceValue = catalog;
            soDoor.FindProperty("isNeswAxis").boolValue = isNeswAxis;
            soDoor.FindProperty("state").intValue = IsometricDoorShowcase.StateOpen;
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
                FlatCellCenter(conduitMap, 7, 5),
                FlatCellCenter(conduitMap, 7, 2),
                FlatCellCenter(conduitMap, 4, 2),
                FlatCellCenter(conduitMap, 2, 2),
                FlatCellCenter(conduitMap, 2, 5),
                FlatCellCenter(conduitMap, 1, 5)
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
