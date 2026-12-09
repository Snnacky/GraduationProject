using System;
using System.Collections.Generic;
using System.IO;
using AccessMaze;
using IsometricPrototype.Login;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace IsometricPrototype.Editor
{
    /// <summary>
    /// 一键生成/重建《权限迷城》维护终端登录场景（LoginScene.unity）。
    /// 独立于 Tools/Setup Isometric 2.5D Scene，复用 IsoV3 美术、VisionCone 与 UiSkinV2。
    /// </summary>
    public static class LoginSceneSetup
    {
        public const string LoginScenePath = "Assets/IsometricPrototype/Scenes/LoginScene.unity";
        public const string PrototypeScenePath = "Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity";

        private const string Renderer2DAssetPath = "Assets/Settings/Renderer2D.asset";
        private const string UiSkinAssetPath = "Assets/AccessMaze/Generated/UiV2/UiSkinV2.asset";
        private const string WhiteSpriteAssetPath = "Assets/AccessMaze/Generated/White.png";
        private const string LoginArtDir = "Assets/IsometricPrototype/Art/Login";
        private const string SplashScrimPath = LoginArtDir + "/login_scrim_splash_radial.png";
        private const string HubScrimPath = LoginArtDir + "/login_scrim_hub_gradient.png";
        private const string BackdropVolumeProfilePath = "Assets/IsometricPrototype/LoginBackdropVolumeProfile.asset";

        private const int RoomWidth = 10;
        private const int RoomHeight = 10;
        private const float CameraOrthoSize = 3.55f;

        private const string LoginCameraObjectName = "Camera_C1_ReadOnly";
        private const string LoginCameraRiserObjectName = "Camera_C1_WallRiser";
        // 登录机房监控贴东北后墙朝机房中央数据台与矮墙缓扫，采用西南向只读机身与立管。
        private const int LoginCameraSpriteIndex = 6;
        private const int LoginCameraRiserSpriteIndex = 2;
        private static readonly Vector2 LoginCameraBaseFacing = new Vector2(-0.55f, -0.835f).normalized;

        private const int MaskNE = 1;
        private const int MaskSE = 2;
        private const int MaskSW = 4;
        private const int MaskNW = 8;

        [MenuItem("Tools/Setup Login Scene")]
        public static void SetupLoginScene()
        {
            EnsureDirectories();
            ConfigureTransparencySorting();

            IsometricArtCatalog catalog = LoadCatalogOrImport();
            UiSkinSet uiSkin = AssetDatabase.LoadAssetAtPath<UiSkinSet>(UiSkinAssetPath);
            if (uiSkin == null)
                throw new InvalidOperationException("未找到 UiSkinV2 资产：" + UiSkinAssetPath);

            Font primaryFont = ProjectTypography.LoadPrimaryFont();
            Sprite whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpriteAssetPath);
            EnsureLoginScrimSprites(out Sprite splashScrimSprite, out Sprite hubScrimSprite);
            VolumeProfile volumeProfile = EnsureBackdropVolumeProfile();

            Scene scene = BuildScene(catalog, uiSkin, primaryFont, whiteSprite, splashScrimSprite, hubScrimSprite, volumeProfile);
            EditorSceneManager.SaveScene(scene, LoginScenePath);
            UpdateBuildSettingsOrder();
            AssetDatabase.SaveAssets();

            Debug.Log("[LoginSceneSetup] Built LoginScene and updated Build Settings (Index 0 = LoginScene, Index 1 = Isometric25DPrototype): " + LoginScenePath);
        }

        [MenuItem("Tools/Refresh Login Scene Camera", true)]
        public static bool ValidateRefreshLoginSceneCamera()
        {
            return !EditorApplication.isPlayingOrWillChangePlaymode && IsLoginSceneActive();
        }

        /// <summary>
        /// 仅在 LoginScene 为活动场景且非运行状态时局部同步监控机身、立管、透镜锚点、光束绑定与扫视基准，
        /// 不重建场景、不修改 Build Settings，并在刷新完成后保存当前 LoginScene。
        /// </summary>
        [MenuItem("Tools/Refresh Login Scene Camera")]
        public static void RefreshLoginSceneCamera()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先停止运行模式，再刷新 LoginScene 监控。");

            Scene activeScene = EditorSceneManager.GetActiveScene();
            if (!IsLoginScenePath(activeScene.path))
                throw new InvalidOperationException("仅可在活动场景为 LoginScene.unity 时执行 Tools/Refresh Login Scene Camera。");

            RefreshLoginCameraInScene(activeScene, saveScene: true);
        }

        /// <summary>
        /// 对指定登录场景执行局部监控同步；先完整校验资产与必要节点，缺失时清晰报错且不生成半成品。
        /// </summary>
        public static ProjectedVisionCone RefreshLoginCameraInScene(Scene scene, bool saveScene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先停止运行模式，再刷新 LoginScene 监控。");
            if (!scene.IsValid() || !scene.isLoaded)
                throw new InvalidOperationException("目标登录场景无效或尚未加载。");

            IsometricArtCatalog catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(IsometricArtV3Importer.CatalogAssetPath);
            ValidateLoginCameraCatalog(catalog);

            SpriteRenderer cameraSr = FindNamedComponentInScene<SpriteRenderer>(scene, LoginCameraObjectName);
            if (cameraSr == null)
                throw new InvalidOperationException("当前 LoginScene 缺少必要节点或 SpriteRenderer：" + LoginCameraObjectName);

            SpriteRenderer riserSr = FindNamedComponentInScene<SpriteRenderer>(scene, LoginCameraRiserObjectName);
            if (riserSr == null)
                throw new InvalidOperationException("当前 LoginScene 缺少必要节点或 SpriteRenderer：" + LoginCameraRiserObjectName);

            LoginBackdropDirector director = FindComponentInScene<LoginBackdropDirector>(scene);
            if (director == null)
                throw new InvalidOperationException("当前 LoginScene 缺少必要组件：LoginBackdropDirector。");

            ProjectedVisionCone visionCone = ApplyLoginCameraConfiguration(cameraSr, riserSr, director, catalog, legacyWallOccluder: null);
            Physics2D.SyncTransforms();
            visionCone.Rebuild();

            EditorSceneManager.MarkSceneDirty(scene);
            if (saveScene)
            {
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[LoginSceneSetup] 已局部刷新并保存 LoginScene 监控外观与透镜光束：" + scene.path);
            }

            return visionCone;
        }

        private static bool IsLoginSceneActive()
        {
            Scene activeScene = EditorSceneManager.GetActiveScene();
            return activeScene.IsValid() && activeScene.isLoaded && IsLoginScenePath(activeScene.path);
        }

        private static bool IsLoginScenePath(string scenePath)
        {
            return !string.IsNullOrEmpty(scenePath)
                && string.Equals(scenePath.Replace('\\', '/'), LoginScenePath, StringComparison.OrdinalIgnoreCase);
        }

        private static void ValidateLoginCameraCatalog(IsometricArtCatalog catalog)
        {
            if (catalog == null)
                throw new InvalidOperationException("未找到 IsometricArtCatalog 资产：" + IsometricArtV3Importer.CatalogAssetPath);
            if (catalog.Cameras == null || catalog.Cameras.Length <= LoginCameraSpriteIndex || catalog.Cameras[LoginCameraSpriteIndex] == null)
                throw new InvalidOperationException("IsometricArtCatalog 缺少西南向只读监控机身精灵 Cameras[6]。");
            if (catalog.ConduitExtras == null || catalog.ConduitExtras.Length <= LoginCameraRiserSpriteIndex || catalog.ConduitExtras[LoginCameraRiserSpriteIndex] == null)
                throw new InvalidOperationException("IsometricArtCatalog 缺少西南向在线立管精灵 ConduitExtras[2]。");
        }

        /// <summary>
        /// 集中维护登录场景监控配置，使新建场景与局部刷新产出一致的机身、立管、透镜锚点、光束绑定与扫视基准。
        /// </summary>
        private static ProjectedVisionCone ApplyLoginCameraConfiguration(
            SpriteRenderer cameraSr,
            SpriteRenderer riserSr,
            LoginBackdropDirector director,
            IsometricArtCatalog catalog,
            Collider2D legacyWallOccluder)
        {
            ValidateLoginCameraCatalog(catalog);

            Undo.RecordObject(cameraSr, "同步登录监控机身外观");
            cameraSr.sprite = catalog.Cameras[LoginCameraSpriteIndex];
            EditorUtility.SetDirty(cameraSr);

            Undo.RecordObject(riserSr, "同步登录监控立管外观");
            riserSr.sprite = catalog.ConduitExtras[LoginCameraRiserSpriteIndex];
            EditorUtility.SetDirty(riserSr);

            // 登录背景监控不追踪玩家（target 保持为空），首次创建定位透镜，重复刷新保留手工微调。
            ProjectedVisionCone visionCone = IsometricCameraVisionBuilder.Attach(cameraSr, legacyWallOccluder, null);
            Undo.RecordObject(visionCone, "同步登录监控扫视基准");
            visionCone.Facing = LoginCameraBaseFacing;
            EditorUtility.SetDirty(visionCone);

            if (director != null)
            {
                Undo.RecordObject(director, "同步登录背景导演监控绑定");
                SerializedObject soDir = new SerializedObject(director);
                soDir.FindProperty("cameraVisionCone").objectReferenceValue = visionCone;
                soDir.FindProperty("baseGroundFacing").vector2Value = LoginCameraBaseFacing;
                soDir.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(director);
            }

            return visionCone;
        }

        private static T FindNamedComponentInScene<T>(Scene scene, string objectName) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(node.name, objectName, StringComparison.Ordinal))
                    {
                        T component = node.GetComponent<T>();
                        if (component != null) return component;
                    }
                }
            }

            return null;
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }

            return null;
        }

        private static void EnsureDirectories()
        {
            EnsureFolder("Assets", "IsometricPrototype");
            EnsureFolder("Assets/IsometricPrototype", "Scenes");
            EnsureFolder("Assets/IsometricPrototype", "Art");
            EnsureFolder("Assets/IsometricPrototype/Art", "Login");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
                AssetDatabase.CreateFolder(parent, child);
        }

        private static IsometricArtCatalog LoadCatalogOrImport()
        {
            IsometricArtCatalog catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(IsometricArtV3Importer.CatalogAssetPath);
            if (catalog == null || catalog.FloorTiles == null || catalog.FloorTiles.Length < 8 || catalog.FloorTiles[0] == null)
                catalog = IsometricArtV3Importer.ImportAll();
            return catalog;
        }

        private static void ConfigureTransparencySorting()
        {
            if (GraphicsSettings.defaultRenderPipeline != null)
            {
                UnityEngine.Object rendererAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(Renderer2DAssetPath);
                if (rendererAsset == null) return;

                SerializedObject serializedRenderer = new SerializedObject(rendererAsset);
                SerializedProperty modeProp = serializedRenderer.FindProperty("m_TransparencySortMode");
                SerializedProperty axisProp = serializedRenderer.FindProperty("m_TransparencySortAxis");
                if (modeProp != null && axisProp != null)
                {
                    modeProp.intValue = (int)TransparencySortMode.CustomAxis;
                    axisProp.vector3Value = new Vector3(0f, 1f, 0f);
                    serializedRenderer.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(rendererAsset);
                }
            }
            else
            {
                GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
                GraphicsSettings.transparencySortAxis = new Vector3(0f, 1f, 0f);
            }
        }

        private static Scene BuildScene(
            IsometricArtCatalog initialCatalog,
            UiSkinSet uiSkin,
            Font font,
            Sprite whiteSprite,
            Sprite splashScrimSprite,
            Sprite hubScrimSprite,
            VolumeProfile volumeProfile)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // NewScene 后重新加载资产引用，避免场景切换清理临时句柄。
            IsometricArtCatalog catalog = AssetDatabase.LoadAssetAtPath<IsometricArtCatalog>(IsometricArtV3Importer.CatalogAssetPath) ?? initialCatalog;
            if (catalog == null || catalog.FloorTiles == null || catalog.FloorTiles.Length < 8)
                throw new InvalidOperationException("IsometricArtCatalog 缺失或未正确导入。");
            uiSkin = AssetDatabase.LoadAssetAtPath<UiSkinSet>(UiSkinAssetPath);
            if (uiSkin == null)
                throw new InvalidOperationException("未找到 UiSkinV2 资产：" + UiSkinAssetPath);
            font = ProjectTypography.LoadPrimaryFont();
            whiteSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpriteAssetPath);
            splashScrimSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SplashScrimPath) ?? splashScrimSprite;
            hubScrimSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HubScrimPath) ?? hubScrimSprite;
            volumeProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BackdropVolumeProfilePath) ?? volumeProfile;

            // 1. Global Light 2D（阶段 1 默认柔和冷暗，进入阶段 2 后由 LoginBackdropDirector 平滑回亮）
            var lightGo = new GameObject("Global Light 2D");
            Light2D globalLight = lightGo.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.color = new Color(0.76f, 0.85f, 0.96f, 1f);
            globalLight.intensity = 0.62f;

            // 1b. Global URP Post-Processing Volume（仅作用于 2.5D 机房背景，不改变前景 Overlay UI）
            var volumeGo = new GameObject("BackdropPostVolume");
            Volume postVolume = volumeGo.AddComponent<Volume>();
            postVolume.isGlobal = true;
            postVolume.priority = 1f;
            postVolume.sharedProfile = volumeProfile;

            // 2. Isometric Z as Y Server Room Grid
            var gridGo = new GameObject("ServerRoomGrid");
            Grid grid = gridGo.AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.IsometricZAsY;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            grid.cellSwizzle = GridLayout.CellSwizzle.XYZ;

            Tilemap groundMap = CreateTilemap(gridGo.transform, "GroundTilemap", -10, TilemapRenderer.Mode.Chunk);
            PaintServerRoomFloor(groundMap, catalog);

            Tilemap conduitMap = CreateTilemap(gridGo.transform, "ConduitTilemap", -8, TilemapRenderer.Mode.Chunk);
            PaintServerRoomConduits(conduitMap, catalog);

            Tilemap decalMap = CreateTilemap(gridGo.transform, "DecalTilemap", -7, TilemapRenderer.Mode.Chunk);
            PaintServerRoomDecals(decalMap, catalog);

            Tilemap wallMap = CreateTilemap(gridGo.transform, "WallTilemap", 0, TilemapRenderer.Mode.Individual);
            Rigidbody2D wallBody = wallMap.gameObject.AddComponent<Rigidbody2D>();
            wallBody.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D wallCollider = wallMap.gameObject.AddComponent<TilemapCollider2D>();
            wallCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
            CompositeCollider2D compositeCollider = wallMap.gameObject.AddComponent<CompositeCollider2D>();
            compositeCollider.geometryType = CompositeCollider2D.GeometryType.Polygons;
            PaintServerRoomWalls(wallMap, catalog);

            groundMap.RefreshAllTiles();
            conduitMap.RefreshAllTiles();
            decalMap.RefreshAllTiles();
            wallMap.RefreshAllTiles();
            wallCollider.ProcessTilemapChanges();
            compositeCollider.GenerateGeometry();

            // 3. 严格贴合地面菱形外沿的物理围合边界，保证 VisionCone 绝不溢出机房地面
            CreateRoomVisionBoundary(gridGo.transform, groundMap, out Vector2 floorSouth, out Vector2 floorEast, out Vector2 floorNorth, out Vector2 floorWest);

            // 4. 机房设备、立柱/机柜与实时监控 C1（使用集中维护的登录监控配置）
            var propsRoot = new GameObject("ServerRoomDevices");
            SpriteRenderer cameraSr = CreateWorldSprite(propsRoot.transform, groundMap, LoginCameraObjectName, new Vector3Int(8, 5, 0), catalog.Cameras[LoginCameraSpriteIndex], null, addCollider: false);
            SpriteRenderer riserSr = CreateWorldSprite(propsRoot.transform, groundMap, LoginCameraRiserObjectName, new Vector3Int(8, 5, 0), catalog.ConduitExtras[LoginCameraRiserSpriteIndex], null, addCollider: false, sortingOrder: -2);
            ProjectedVisionCone visionCone = ApplyLoginCameraConfiguration(cameraSr, riserSr, director: null, catalog, compositeCollider);

            // 关键互动节点：中继 J1、门禁 D1、数据终端 T1、维护终端 M1
            SpriteRenderer relaySr = CreateWorldSprite(propsRoot.transform, groundMap, "NetworkRelay_J1", new Vector3Int(4, 4, 0), catalog.Relays[0], catalog.Shadows[1], addCollider: true);
            SpriteRenderer doorSr = CreateWorldSprite(propsRoot.transform, groundMap, "Door_D1_Standby", new Vector3Int(4, 1, 0), catalog.DoorComposite[4], null, addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "DataTerminal_T1", new Vector3Int(6, 6, 0), catalog.DataTerminals[4], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "MaintenanceTerminal_M1", new Vector3Int(2, 7, 0), catalog.MaintenanceTerminals[5], catalog.Shadows[1], addCollider: true);

            // 机房工业布景（后墙机柜、配电柜、线缆箱）
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_01", new Vector3Int(4, 8, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_02", new Vector3Int(5, 8, 0), catalog.Props[0], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_03_Alert", new Vector3Int(6, 8, 0), catalog.Props[2], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "ServerRack_04", new Vector3Int(8, 7, 0), catalog.Props[1], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "JunctionBox_01", new Vector3Int(7, 8, 0), catalog.Props[6], catalog.Shadows[1], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_01", new Vector3Int(1, 7, 0), catalog.Props[4], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "PowerCabinet_02", new Vector3Int(1, 6, 0), catalog.Props[4], catalog.Shadows[2], addCollider: true);
            CreateWorldSprite(propsRoot.transform, groundMap, "CableCrate_01", new Vector3Int(2, 2, 0), catalog.Props[7], catalog.Shadows[1], addCollider: true);

            // 沿线流动的轻量化信号脉冲
            CreateConduitPulse(propsRoot.transform, conduitMap, catalog);

            // 设备呼吸指示光点（使用柔和径向脉冲精灵并按实际世界尺寸微缩，杜绝色块遮挡）
            Sprite beaconSprite = (catalog.SignalPulseFrames != null && catalog.SignalPulseFrames.Length > 0)
                ? catalog.SignalPulseFrames[0]
                : whiteSprite;
            SpriteRenderer c1Glow = CreateStatusBeacon(cameraSr.transform, "C1_StatusGlow", new Vector3(0f, 0.36f, 0f), UiV2Palette.ReleasingAmber, beaconSprite, 0.24f);
            SpriteRenderer j1Glow = CreateStatusBeacon(relaySr.transform, "J1_StatusGlow", new Vector3(0f, 0.32f, 0f), UiV2Palette.Cyan, beaconSprite, 0.24f);
            SpriteRenderer d1Glow = CreateStatusBeacon(doorSr.transform, "D1_StatusGlow", new Vector3(0f, 0.38f, 0f), UiV2Palette.AuthorizedBlue, beaconSprite, 0.24f);

            // 同步 2D 物理并立即重建静态预览视锥，确保场景保存时已精准裁切
            Physics2D.SyncTransforms();
            visionCone.Rebuild();

            // 5. 正交主相机 + LoginBackdropDirector
            Vector3 roomCenter = groundMap.GetCellCenterWorld(new Vector3Int(RoomWidth / 2, RoomHeight / 2, 0));
            Vector3 splashCamPos = new Vector3(roomCenter.x, roomCenter.y - 0.12f, -10f);
            Vector3 hubCamPos = new Vector3(roomCenter.x - 1.25f, roomCenter.y - 0.14f, -10f);

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = splashCamPos;

            Camera cam = cameraGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = CameraOrthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(7, 14, 22, 255);
            cameraGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData camData = cameraGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            LoginBackdropDirector director = cameraGo.AddComponent<LoginBackdropDirector>();
            SerializedObject soDir = new SerializedObject(director);
            soDir.FindProperty("backdropCamera").objectReferenceValue = cam;
            soDir.FindProperty("cameraVisionCone").objectReferenceValue = visionCone;
            soDir.FindProperty("globalLight").objectReferenceValue = globalLight;
            soDir.FindProperty("postProcessVolume").objectReferenceValue = postVolume;
            soDir.FindProperty("splashLightIntensity").floatValue = 0.62f;
            soDir.FindProperty("hubLightIntensity").floatValue = 0.96f;
            soDir.FindProperty("splashLightColor").colorValue = new Color(0.76f, 0.85f, 0.96f, 1f);
            soDir.FindProperty("hubLightColor").colorValue = new Color(0.93f, 0.97f, 1f, 1f);
            soDir.FindProperty("splashSaturation").floatValue = -34f;
            soDir.FindProperty("hubSaturation").floatValue = -6f;
            soDir.FindProperty("splashExposure").floatValue = -0.22f;
            soDir.FindProperty("hubExposure").floatValue = 0f;
            soDir.FindProperty("splashVignetteIntensity").floatValue = 0.34f;
            soDir.FindProperty("hubVignetteIntensity").floatValue = 0.18f;
            soDir.FindProperty("baseGroundFacing").vector2Value = LoginCameraBaseFacing;
            soDir.FindProperty("sweepHalfAngleDegrees").floatValue = 26f;
            soDir.FindProperty("sweepFrequency").floatValue = 0.65f;
            soDir.FindProperty("splashCameraPosition").vector3Value = splashCamPos;
            soDir.FindProperty("hubCameraPosition").vector3Value = hubCamPos;
            soDir.FindProperty("cameraSmoothTime").floatValue = 0.35f;
            soDir.FindProperty("driftAmplitudeX").floatValue = 0.08f;
            soDir.FindProperty("driftAmplitudeY").floatValue = 0.045f;
            soDir.FindProperty("roomFloorSouth").vector2Value = floorSouth;
            soDir.FindProperty("roomFloorEast").vector2Value = floorEast;
            soDir.FindProperty("roomFloorNorth").vector2Value = floorNorth;
            soDir.FindProperty("roomFloorWest").vector2Value = floorWest;

            SerializedProperty indArr = soDir.FindProperty("indicatorRenderers");
            SerializedProperty colArr = soDir.FindProperty("indicatorColors");
            SerializedProperty phArr = soDir.FindProperty("indicatorPhaseOffsets");
            indArr.arraySize = 3;
            colArr.arraySize = 3;
            phArr.arraySize = 3;
            indArr.GetArrayElementAtIndex(0).objectReferenceValue = c1Glow;
            indArr.GetArrayElementAtIndex(1).objectReferenceValue = j1Glow;
            indArr.GetArrayElementAtIndex(2).objectReferenceValue = d1Glow;
            colArr.GetArrayElementAtIndex(0).colorValue = new Color(UiV2Palette.ReleasingAmber.r, UiV2Palette.ReleasingAmber.g, UiV2Palette.ReleasingAmber.b, 0.85f);
            colArr.GetArrayElementAtIndex(1).colorValue = new Color(UiV2Palette.Cyan.r, UiV2Palette.Cyan.g, UiV2Palette.Cyan.b, 0.85f);
            colArr.GetArrayElementAtIndex(2).colorValue = new Color(UiV2Palette.AuthorizedBlue.r, UiV2Palette.AuthorizedBlue.g, UiV2Palette.AuthorizedBlue.b, 0.85f);
            phArr.GetArrayElementAtIndex(0).floatValue = 0.0f;
            phArr.GetArrayElementAtIndex(1).floatValue = 1.4f;
            phArr.GetArrayElementAtIndex(2).floatValue = 2.8f;
            soDir.ApplyModifiedPropertiesWithoutUndo();

            // 6. 单一 EventSystem（InputSystemUIInputModule）
            var eventSystemGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystemGo.transform.position = Vector3.zero;

            // 7. 1600×900 维护终端 uGUI Canvas
            BuildLoginCanvas(director, uiSkin, font, whiteSprite, splashScrimSprite, hubScrimSprite);

            return scene;
        }

        private static void EnsureLoginScrimSprites(out Sprite splashSprite, out Sprite hubSprite)
        {
            WriteSplashRadialScrimPng(SplashScrimPath, 256, 144);
            WriteHubGradientScrimPng(HubScrimPath, 256, 16);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureScrimTextureImporter(SplashScrimPath);
            ConfigureScrimTextureImporter(HubScrimPath);

            splashSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SplashScrimPath);
            hubSprite = AssetDatabase.LoadAssetAtPath<Sprite>(HubScrimPath);
        }

        private static void WriteSplashRadialScrimPng(string assetPath, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Color32[] pixels = new Color32[width * height];
                const float baseR = 7f / 255f;
                const float baseG = 14f / 255f;
                const float baseB = 23f / 255f;

                for (int y = 0; y < height; y++)
                {
                    float v = y / (float)(height - 1);
                    for (int x = 0; x < width; x++)
                    {
                        float u = x / (float)(width - 1);

                        // 居中偏下（对应 SplashContent Y≈54%）的高斯羽化暗晕，零矩形硬边
                        float dxCenter = (u - 0.50f) / 0.28f;
                        float dyCenter = (v - 0.46f) / 0.24f;
                        float centerGlow = Mathf.Exp(-0.5f * (dxCenter * dxCenter + dyCenter * dyCenter));

                        // 四周柔和广角暗角，突出中心画面层次
                        float dxEdge = (u - 0.50f) * 2f;
                        float dyEdge = (v - 0.50f) * 2f;
                        float edgeDist = Mathf.Clamp01(Mathf.Sqrt(dxEdge * dxEdge + dyEdge * dyEdge) / 1.35f);
                        float edgeVignette = edgeDist * edgeDist * 0.28f;

                        // 全屏轻冷蓝柔雾 (0.30) + 标题背后羽化暗场 (+0.34) + 四周暗角
                        float alpha = Mathf.Clamp01(0.30f + centerGlow * 0.34f + edgeVignette);
                        pixels[y * width + x] = new Color(baseR, baseG, baseB, alpha);
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void WriteHubGradientScrimPng(string assetPath, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                Color32[] pixels = new Color32[width * height];
                const float baseR = 7f / 255f;
                const float baseG = 14f / 255f;
                const float baseB = 22f / 255f;

                for (int x = 0; x < width; x++)
                {
                    float u = x / (float)(width - 1);
                    float alpha;
                    if (u <= 0.34f)
                    {
                        alpha = Mathf.Lerp(0.72f, 0.52f, u / 0.34f);
                    }
                    else if (u <= 0.60f)
                    {
                        float t = (u - 0.34f) / 0.26f;
                        float smooth = t * t * (3f - 2f * t);
                        alpha = Mathf.Lerp(0.52f, 0.05f, smooth);
                    }
                    else
                    {
                        float t = (u - 0.60f) / 0.40f;
                        alpha = Mathf.Lerp(0.05f, 0.24f, t * t);
                    }

                    Color32 col = new Color(baseR, baseG, baseB, alpha);
                    for (int y = 0; y < height; y++)
                    {
                        pixels[y * width + x] = col;
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void ConfigureScrimTextureImporter(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static VolumeProfile EnsureBackdropVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(BackdropVolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, BackdropVolumeProfilePath);
            }

            if (!profile.TryGet(out ColorAdjustments colorAdj))
                colorAdj = profile.Add<ColorAdjustments>(true);
            // VolumeProfile.Add 只创建内存对象，必须显式保存为子资产才能在重载后保留。
            if (!AssetDatabase.Contains(colorAdj))
                AssetDatabase.AddObjectToAsset(colorAdj, profile);
            colorAdj.active = true;
            colorAdj.saturation.Override(-34f);
            colorAdj.postExposure.Override(-0.22f);
            colorAdj.contrast.Override(-4f);

            if (!profile.TryGet(out Vignette vignette))
                vignette = profile.Add<Vignette>(true);
            if (!AssetDatabase.Contains(vignette))
                AssetDatabase.AddObjectToAsset(vignette, profile);
            vignette.active = true;
            vignette.color.Override(new Color32(5, 11, 18, 255));
            vignette.intensity.Override(0.34f);
            vignette.smoothness.Override(0.45f);
            vignette.rounded.Override(false);

            EditorUtility.SetDirty(colorAdj);
            EditorUtility.SetDirty(vignette);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        private static void PaintServerRoomFloor(Tilemap groundMap, IsometricArtCatalog catalog)
        {
            for (int y = 0; y < RoomHeight; y++)
            {
                for (int x = 0; x < RoomWidth; x++)
                {
                    int idx = ((x + y) % 3 == 0) ? 1 : 0;

                    if (x >= 1 && x <= 3 && y >= 5 && y <= 7)
                        idx = 2; // Safe Alcove
                    else if (x >= 5 && x <= 8 && y >= 3 && y <= 7)
                        idx = 3; // Monitored Zone

                    if (x == 5 && y >= 6 && y <= 7)
                        idx = 7; // Caution NW-SE
                    else if (y == 2 && x >= 6 && x <= 8)
                        idx = 6; // Caution NE-SW

                    if ((x == 2 && y == 4) || (x == 7 && y == 4) || (x == 6 && y == 7))
                        idx = 4; // Vent Grate
                    else if ((x == 3 && y == 6) || (x == 7 && y == 2))
                        idx = 5; // Access Hatch

                    groundMap.SetTile(new Vector3Int(x, y, 0), catalog.FloorTiles[idx]);
                }
            }
        }

        private static void PaintServerRoomConduits(Tilemap conduitMap, IsometricArtCatalog catalog)
        {
            var conduits = new Dictionary<Vector2Int, int>();
            AddConduitPath(conduits, new[]
            {
                new Vector2Int(2, 7),
                new Vector2Int(4, 7),
                new Vector2Int(4, 1)
            });
            AddConduitPath(conduits, new[]
            {
                new Vector2Int(4, 4),
                new Vector2Int(6, 4),
                new Vector2Int(6, 6),
                new Vector2Int(8, 6),
                new Vector2Int(8, 5)
            });

            foreach (KeyValuePair<Vector2Int, int> kv in conduits)
            {
                int mask = Mathf.Clamp(kv.Value, 0, 15);
                conduitMap.SetTile(new Vector3Int(kv.Key.x, kv.Key.y, 0), catalog.ConduitOnlineTiles[mask]);
            }
        }

        private static void PaintServerRoomDecals(Tilemap decalMap, IsometricArtCatalog catalog)
        {
            decalMap.SetTile(new Vector3Int(3, 7, 0), catalog.DecalTiles[5]);  // Maintenance Zone
            decalMap.SetTile(new Vector3Int(4, 4, 0), catalog.DecalTiles[10]); // Safe Alcove Frame at Relay J1
            decalMap.SetTile(new Vector3Int(4, 2, 0), catalog.DecalTiles[1]);  // Arrow towards Door D1
            decalMap.SetTile(new Vector3Int(6, 5, 0), catalog.DecalTiles[4]);  // Hazard Stripe near Data Terminal
            decalMap.SetTile(new Vector3Int(2, 6, 0), catalog.DecalTiles[8]);  // Power Socket
        }

        private static void PaintServerRoomWalls(Tilemap wallMap, IsometricArtCatalog catalog)
        {
            int maxX = RoomWidth - 1;  // 9
            int maxY = RoomHeight - 1; // 9

            // 后侧全高围墙：北西边 y = 9，北东边 x = 9
            wallMap.SetTile(new Vector3Int(maxX, maxY, 0), catalog.WallFullTiles[3]); // Corner N
            wallMap.SetTile(new Vector3Int(0, maxY, 0), catalog.WallFullTiles[5]);    // Corner W
            for (int x = 1; x < maxX; x++)
            {
                Tile t = (x == 3 || x == 7) ? catalog.WallDetailTiles[4] : catalog.WallFullTiles[1];
                wallMap.SetTile(new Vector3Int(x, maxY, 0), t);
            }

            for (int y = 2; y < maxY; y++)
            {
                Tile t = (y == 4 || y == 7) ? catalog.WallDetailTiles[5] : catalog.WallFullTiles[2];
                wallMap.SetTile(new Vector3Int(maxX, y, 0), t);
            }
            wallMap.SetTile(new Vector3Int(maxX, 1, 0), catalog.WallDetailTiles[3]); // SE End Bumper
            wallMap.SetTile(new Vector3Int(0, maxY - 1, 0), catalog.WallDetailTiles[3]); // West End Bumper

            // 内部矮墙与立柱（位于监控 C1 扫视通道中，产生真实锐利截断阴影）
            wallMap.SetTile(new Vector3Int(5, 5, 0), catalog.WallLowTiles[0]);     // Low Pillar
            wallMap.SetTile(new Vector3Int(5, 4, 0), catalog.WallDetailTiles[7]); // Low Glass NW-SE
            wallMap.SetTile(new Vector3Int(5, 3, 0), catalog.WallLowTiles[2]);     // Low Straight NW-SE
            wallMap.SetTile(new Vector3Int(3, 3, 0), catalog.WallLowTiles[0]);     // Foreground Low Pillar
        }

        private static void CreateRoomVisionBoundary(
            Transform gridParent,
            Tilemap groundMap,
            out Vector2 south,
            out Vector2 east,
            out Vector2 north,
            out Vector2 west)
        {
            Vector3 wSouth = groundMap.CellToWorld(new Vector3Int(0, 0, 0));
            Vector3 wEast = groundMap.CellToWorld(new Vector3Int(RoomWidth, 0, 0));
            Vector3 wNorth = groundMap.CellToWorld(new Vector3Int(RoomWidth, RoomHeight, 0));
            Vector3 wWest = groundMap.CellToWorld(new Vector3Int(0, RoomHeight, 0));

            south = new Vector2(wSouth.x, wSouth.y);
            east = new Vector2(wEast.x, wEast.y);
            north = new Vector2(wNorth.x, wNorth.y);
            west = new Vector2(wWest.x, wWest.y);

            // 向房间内微缩 0.06 格，保证射线与描边轮廓完全落在可视地砖以内
            Vector2 center = (south + east + north + west) * 0.25f;
            Vector2 iSouth = Vector2.Lerp(south, center, 0.015f);
            Vector2 iEast = Vector2.Lerp(east, center, 0.015f);
            Vector2 iNorth = Vector2.Lerp(north, center, 0.015f);
            Vector2 iWest = Vector2.Lerp(west, center, 0.015f);

            var boundaryGo = new GameObject("RoomVisionBoundary");
            boundaryGo.transform.SetParent(gridParent, false);
            EdgeCollider2D edge = boundaryGo.AddComponent<EdgeCollider2D>();
            edge.points = new[] { iSouth, iEast, iNorth, iWest, iSouth };
        }

        private static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder, TilemapRenderer.Mode mode)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Tilemap tm = go.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0.5f, 0f);
            TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingLayerName = "Default";
            renderer.sortingOrder = sortingOrder;
            renderer.sortOrder = TilemapRenderer.SortOrder.TopRight;
            renderer.mode = mode;
            return tm;
        }

        private static SpriteRenderer CreateWorldSprite(
            Transform parent, Tilemap tilemap, string name, Vector3Int cell,
            Sprite sprite, Sprite shadowSprite, bool addCollider, int sortingOrder = 0)
        {
            Vector3 center = tilemap.GetCellCenterWorld(cell);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(center.x, center.y, 0f);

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
                var shGo = new GameObject("ContactShadow");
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

        private static SpriteRenderer CreateStatusBeacon(
            Transform parent, string name, Vector3 localOffset, Color color, Sprite sprite, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.localScale = new Vector3(size, size, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingLayerName = "Default";
            sr.sortingOrder = 5;
            return sr;
        }

        private static void CreateConduitPulse(Transform parent, Tilemap conduitMap, IsometricArtCatalog catalog)
        {
            var go = new GameObject("AmbientSignalPulse");
            go.transform.SetParent(parent, false);
            Vector3[] path =
            {
                FlatCellCenter(conduitMap, 8, 5),
                FlatCellCenter(conduitMap, 8, 6),
                FlatCellCenter(conduitMap, 6, 6),
                FlatCellCenter(conduitMap, 6, 4),
                FlatCellCenter(conduitMap, 4, 4),
                FlatCellCenter(conduitMap, 4, 7),
                FlatCellCenter(conduitMap, 2, 7)
            };
            go.transform.position = path[0];

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = catalog.SignalPulseFrames[0];
            sr.sortingLayerName = "Default";
            sr.sortingOrder = -6;
            sr.spriteSortPoint = SpriteSortPoint.Center;
            sr.color = new Color(UiV2Palette.Cyan.r, UiV2Palette.Cyan.g, UiV2Palette.Cyan.b, 0.85f);

            IsometricPulseAnimator anim = go.AddComponent<IsometricPulseAnimator>();
            SerializedObject so = new SerializedObject(anim);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("speed").floatValue = 1.45f;
            so.FindProperty("isActive").boolValue = true;
            SerializedProperty wp = so.FindProperty("waypoints");
            wp.arraySize = path.Length;
            for (int i = 0; i < path.Length; i++)
                wp.GetArrayElementAtIndex(i).vector3Value = path[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Vector3 FlatCellCenter(Tilemap tilemap, int x, int y)
        {
            Vector3 c = tilemap.GetCellCenterWorld(new Vector3Int(x, y, 0));
            return new Vector3(c.x, c.y, 0f);
        }

        private static void AddConduitPath(Dictionary<Vector2Int, int> map, Vector2Int[] corners)
        {
            for (int i = 0; i < corners.Length - 1; i++)
            {
                Vector2Int cur = corners[i];
                Vector2Int dst = corners[i + 1];
                int stepX = Math.Sign(dst.x - cur.x);
                int stepY = Math.Sign(dst.y - cur.y);
                while (cur != dst)
                {
                    Vector2Int next = new Vector2Int(cur.x + stepX, cur.y + stepY);
                    if (stepX > 0) { AddMask(map, cur, MaskNE); AddMask(map, next, MaskSW); }
                    else if (stepX < 0) { AddMask(map, cur, MaskSW); AddMask(map, next, MaskNE); }
                    else if (stepY > 0) { AddMask(map, cur, MaskNW); AddMask(map, next, MaskSE); }
                    else if (stepY < 0) { AddMask(map, cur, MaskSE); AddMask(map, next, MaskNW); }
                    cur = next;
                }
            }
        }

        private static void AddMask(Dictionary<Vector2Int, int> map, Vector2Int cell, int bit)
        {
            map[cell] = map.TryGetValue(cell, out int existing) ? (existing | bit) : bit;
        }

        private static void BuildLoginCanvas(
            LoginBackdropDirector director,
            UiSkinSet uiSkin,
            Font font,
            Sprite whiteSprite,
            Sprite splashScrimSprite,
            Sprite hubScrimSprite)
        {
            var canvasGo = new GameObject("LoginCanvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster),
                typeof(AudioSource),
                typeof(LoginScreenController));

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            AudioSource uiAudio = canvasGo.GetComponent<AudioSource>();
            uiAudio.playOnAwake = false;
            uiAudio.spatialBlend = 0f;

            Transform root = canvasGo.transform;
            LoginScreenController controller = canvasGo.GetComponent<LoginScreenController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("backdropDirector").objectReferenceValue = director;
            so.FindProperty("uiSkin").objectReferenceValue = uiSkin;
            so.FindProperty("uiAudioSource").objectReferenceValue = uiAudio;

            // Layer 1: Screen Effects (Scanlines + Stage 1 Radial Soft Scrim + Stage 2 Left-to-Right Gradient Scrim)
            UnityEngine.UI.Image scanlines = CreateStretchImage(root, "ScanlinesOverlay", uiSkin.PatternScanlines, new Color(1f, 1f, 1f, 0.055f), raycast: false);
            if (uiSkin.PatternScanlines != null) scanlines.type = UnityEngine.UI.Image.Type.Tiled;
            UnityEngine.UI.Image splashScrim = CreateStretchImage(root, "SplashScrimOverlay", splashScrimSprite != null ? splashScrimSprite : whiteSprite, Color.white, raycast: false);
            UnityEngine.UI.Image hubScrim = CreateStretchImage(root, "HubScrimOverlay", hubScrimSprite != null ? hubScrimSprite : whiteSprite, new Color(1f, 1f, 1f, 0f), raycast: false);
            so.FindProperty("vignetteOverlay").objectReferenceValue = splashScrim;
            so.FindProperty("hubScrimOverlay").objectReferenceValue = hubScrim;

            // Layer 2: CCTV Frame & Telemetry
            BuildCctvOverlay(root, font, whiteSprite, so);

            // Layer 3: Stage 1 Lockout Splash
            BuildStage1Splash(root, uiSkin, font, whiteSprite, so);

            // Layer 4: Stage 2 Left Terminal Rail
            BuildLeftTerminalRail(root, uiSkin, font, whiteSprite, so);

            // Layer 5: Bottom-Right Live Facility Chip
            BuildLiveStatusChip(root, uiSkin, font, whiteSprite, so);

            // Layer 6: Stage 2 Right 60% Translucent Workspace Panel
            BuildRightWorkspacePanel(root, uiSkin, font, whiteSprite, so);

            // Layer 7: Handshake 0.45s Overlay
            BuildHandshakeOverlay(root, uiSkin, font, whiteSprite, so);

            // Layer 8: Enter Facility 0.4s Loading Overlay
            BuildEnterFacilityOverlay(root, uiSkin, font, whiteSprite, so);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(controller);
        }

        private static void BuildCctvOverlay(Transform root, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform cctv = CreateStretchRect(root, "CctvFrame", 24f, 24f, 24f, 24f);
            Color cornerColor = new Color(UiV2Palette.SteelBorder.r, UiV2Palette.SteelBorder.g, UiV2Palette.SteelBorder.b, 0.62f);

            // 4 L-shaped 28x28 corner brackets
            CreateCornerBracket(cctv, "CornerTL", new Vector2(0f, 1f), 1f, -1f, cornerColor, whiteSprite);
            CreateCornerBracket(cctv, "CornerTR", new Vector2(1f, 1f), -1f, -1f, cornerColor, whiteSprite);
            CreateCornerBracket(cctv, "CornerBL", new Vector2(0f, 0f), 1f, 1f, cornerColor, whiteSprite);
            CreateCornerBracket(cctv, "CornerBR", new Vector2(1f, 0f), -1f, 1f, cornerColor, whiteSprite);

            // Top-left REC telemetry
            RectTransform tlGroup = CreateAnchoredRect(cctv, "TopLeftTelemetry", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(460f, 28f));
            RectTransform dotRect = CreateAnchoredRect(tlGroup, "RecDot", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(10f, 10f));
            UnityEngine.UI.Image recDot = AddImage(dotRect.gameObject, whiteSprite, UiV2Palette.AlertRed, raycast: false);
            UnityEngine.UI.Text camText = CreateText(tlGroup, "CamStatusText", font, "REC · CAM-00 // SEC-LOCKOUT", 15, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(20f, 0f), Vector2.zero);

            // Top-right NET pill + clock
            RectTransform trGroup = CreateAnchoredRect(cctv, "TopRightTelemetry", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -6f), new Vector2(410f, 30f));

            RectTransform netPillRect = CreateAnchoredRect(trGroup, "NetPill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(142f, 26f));
            UnityEngine.UI.Image netBg = AddImage(netPillRect.gameObject, whiteSprite, new Color(UiV2Palette.ReleasingAmber.r, UiV2Palette.ReleasingAmber.g, UiV2Palette.ReleasingAmber.b, 0.16f), raycast: false);
            AddBorderLines(netPillRect, new Color(UiV2Palette.ReleasingAmber.r, UiV2Palette.ReleasingAmber.g, UiV2Palette.ReleasingAmber.b, 0.52f), 1f, whiteSprite);
            UnityEngine.UI.Text netText = CreateText(netPillRect, "NetPillText", font, "NET: ISOLATED", 14, UiV2Palette.ReleasingAmber, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            UnityEngine.UI.Text clockText = CreateText(trGroup, "ClockText", font, "2026-12-09 13:55:00", 15, UiV2Palette.Muted, TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(176f, 0f), Vector2.zero);

            so.FindProperty("recDotImage").objectReferenceValue = recDot;
            so.FindProperty("camStatusText").objectReferenceValue = camText;
            so.FindProperty("netPillBackground").objectReferenceValue = netBg;
            so.FindProperty("netPillText").objectReferenceValue = netText;
            so.FindProperty("clockText").objectReferenceValue = clockText;
        }

        private static void BuildStage1Splash(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform splashRoot = CreateStretchRect(root, "Stage1_LockoutSplash", 0f, 0f, 0f, 0f);
            CanvasGroup splashGroup = splashRoot.gameObject.AddComponent<CanvasGroup>();

            // Full-screen invisible hit area for click-to-enter
            RectTransform hitRect = CreateStretchRect(splashRoot, "SplashHitArea", 0f, 0f, 0f, 0f);
            UnityEngine.UI.Image hitImg = AddImage(hitRect.gameObject, whiteSprite, new Color(0f, 0f, 0f, 0f), raycast: true);
            UnityEngine.UI.Button hitBtn = hitRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            hitBtn.targetGraphic = hitImg;
            hitBtn.transition = UnityEngine.UI.Selectable.Transition.None;

            // Centered hero cluster slightly below center (Y = -32 on 900p => ~54% from top)
            RectTransform content = CreateAnchoredRect(splashRoot, "SplashContent",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -32f), new Vector2(680f, 330f));

            // Lockout badge
            RectTransform badge = CreateAnchoredRect(content, "LockoutBadge",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -12f), new Vector2(396f, 34f));
            AddImage(badge.gameObject, whiteSprite, new Color(UiV2Palette.ModalAlertBase.r, UiV2Palette.ModalAlertBase.g, UiV2Palette.ModalAlertBase.b, 0.88f), raycast: false);
            AddBorderLines(badge, new Color(UiV2Palette.AlertRed.r, UiV2Palette.AlertRed.g, UiV2Palette.AlertRed.b, 0.62f), 1.5f, whiteSprite);
            RectTransform badgeDot = CreateAnchoredRect(badge, "BadgeDot", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(7f, 7f));
            AddImage(badgeDot.gameObject, whiteSprite, UiV2Palette.AlertRed, raycast: false);
            CreateText(badge, "LockoutBadgeText", font, "设施处于自动封锁状态 · 维护终端待接入", 15, new Color32(255, 184, 186, 255), TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), Vector2.zero);

            // Main Title: 权限迷城 (64px AaYuanWeiTuSi, no bold, subtle cool cyan + dark drop shadow)
            UnityEngine.UI.Text titleCn = CreateText(content, "TitleMainCn", font, "权 限 迷 城", 64, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -138f), new Vector2(0f, -54f));
            UnityEngine.UI.Shadow titleDropShadow = titleCn.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            titleDropShadow.effectColor = new Color(0.02f, 0.05f, 0.09f, 0.85f);
            titleDropShadow.effectDistance = new Vector2(0f, -4f);
            UnityEngine.UI.Shadow titleGlowShadow = titleCn.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            titleGlowShadow.effectColor = new Color(UiV2Palette.Cyan.r, UiV2Palette.Cyan.g, UiV2Palette.Cyan.b, 0.30f);
            titleGlowShadow.effectDistance = new Vector2(0f, -2f);

            // Subtitle: ACCESS MAZE // MAINT-OS
            UnityEngine.UI.Text titleEn = CreateText(content, "TitleSubEn", font, "ACCESS MAZE  //  MAINT-OS", 17, UiV2Palette.Cyan, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -172f), new Vector2(0f, -142f));
            UnityEngine.UI.Shadow subShadow = titleEn.gameObject.AddComponent<UnityEngine.UI.Shadow>();
            subShadow.effectColor = new Color(0.02f, 0.05f, 0.09f, 0.90f);
            subShadow.effectDistance = new Vector2(0f, -2f);

            // Cyan divider line
            RectTransform divRect = CreateAnchoredRect(content, "TitleDivider",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -194f), new Vector2(300f, 2f));
            AddImage(divRect.gameObject, uiSkin.PanelHeaderDivider != null ? uiSkin.PanelHeaderDivider : whiteSprite, UiV2Palette.Cyan, raycast: false);

            // Press Any Key Prompt
            RectTransform promptRect = CreateAnchoredRect(content, "PressPrompt",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -222f), new Vector2(436f, 52f));
            UnityEngine.UI.Image promptFrame = AddSlicedImage(promptRect.gameObject, uiSkin.ButtonPrimaryCyan != null ? uiSkin.ButtonPrimaryCyan : whiteSprite, Color.white, raycast: false);
            UnityEngine.UI.Text promptText = CreateText(promptRect, "PressPromptText", font, ">  按任意键或点击接入维护终端", 19, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            so.FindProperty("splashGroup").objectReferenceValue = splashGroup;
            so.FindProperty("splashContentRect").objectReferenceValue = content;
            so.FindProperty("splashHitButton").objectReferenceValue = hitBtn;
            so.FindProperty("pressPromptFrame").objectReferenceValue = promptFrame;
            so.FindProperty("pressPromptText").objectReferenceValue = promptText;
        }

        private static void BuildLeftTerminalRail(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            // X: 36..548 (width 512px = 32%), Y: top 72 / bottom 48 (height 780px)
            RectTransform rail = CreateAnchoredRect(root, "Stage2_LeftTerminalRail",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-560f, -12f), new Vector2(512f, 780f));
            CanvasGroup railGroup = rail.gameObject.AddComponent<CanvasGroup>();

            // Translucent dark cold steel backing + 9-slice frame + left cyan stripe
            RectTransform backing = CreateStretchRect(rail, "RailBacking", 2f, 2f, 2f, 2f);
            AddImage(backing.gameObject, whiteSprite, new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.88f), raycast: true);

            RectTransform frame = CreateStretchRect(rail, "RailFrame", 0f, 0f, 0f, 0f);
            AddSlicedImage(frame.gameObject, uiSkin.PanelTacticalMain, new Color(1f, 1f, 1f, 0.90f), raycast: false);

            RectTransform leftBar = CreateAnchoredRect(rail, "LeftAccentBar",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(4f, 0f));
            AddImage(leftBar.gameObject, whiteSprite, UiV2Palette.Cyan, raycast: false);

            // Header Block
            RectTransform header = CreateAnchoredRect(rail, "RailHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -26f), new Vector2(-52f, 108f));

            CreateText(header, "RailTitleCn", font, "权限迷城", 32, UiV2Palette.Ink, TextAnchor.UpperLeft,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, -44f), Vector2.zero);
            CreateText(header, "RailTitleEn", font, "ACCESS MAZE", 15, UiV2Palette.Cyan, TextAnchor.UpperRight,
                new Vector2(0.55f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), new Vector2(0f, -10f));

            // Sub-row: ID: MAINT-04  +  TOKENS [icon][icon] 0 / 2
            CreateText(header, "TerminalIdText", font, "TERMINAL ID: MAINT-04", 15, UiV2Palette.Muted, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.55f, 0f), new Vector2(0f, 18f), new Vector2(0f, 44f));

            RectTransform tokenRow = CreateAnchoredRect(header, "TokenStatusRow",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 18f), new Vector2(190f, 26f));
            CreateText(tokenRow, "TokenLabel", font, "TOKENS", 14, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(72f, 0f));
            for (int t = 0; t < 2; t++)
            {
                RectTransform slotRect = CreateAnchoredRect(tokenRow, "TokenSlot_" + t,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(92f + t * 24f, 0f), new Vector2(20f, 20f));
                UnityEngine.UI.Image slotImg = AddImage(slotRect.gameObject, uiSkin.TokenEmpty != null ? uiSkin.TokenEmpty : whiteSprite, new Color32(150, 222, 236, 235), raycast: false);
                slotImg.preserveAspect = true;
            }
            CreateText(tokenRow, "TokenCountText", font, "0 / 2", 15, UiV2Palette.Cyan, TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(132f, 0f), Vector2.zero);

            RectTransform headDiv = CreateAnchoredRect(header, "HeaderDivider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 2f));
            AddImage(headDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            // 5 Main Menu Buttons (height 62px, spacing 12px)
            RectTransform menuContainer = CreateAnchoredRect(rail, "MenuList",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -158f), new Vector2(-52f, 400f));

            UnityEngine.UI.VerticalLayoutGroup menuVlg = menuContainer.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            menuVlg.spacing = 12f;
            menuVlg.childAlignment = TextAnchor.UpperCenter;
            menuVlg.childControlWidth = true;
            menuVlg.childControlHeight = true;
            menuVlg.childForceExpandWidth = true;
            menuVlg.childForceExpandHeight = false;

            (string idx, string title, string tag)[] menuDefs =
            {
                ("01", "接入设施", "SEC-03 DEMO"),
                ("02", "区域选择", $"{LoginSectorCatalog.PlayableCount} / {LoginSectorCatalog.Sectors.Length}"),
                ("03", "操作与规则简报", "MANUAL"),
                ("04", "系统设置", "CONFIG"),
                ("05", "断开连接", "QUIT")
            };

            SerializedProperty menuArr = so.FindProperty("menuButtons");
            menuArr.arraySize = menuDefs.Length;

            for (int i = 0; i < menuDefs.Length; i++)
            {
                var btnGo = new GameObject($"MenuButton_{menuDefs[i].idx}", typeof(RectTransform));
                btnGo.transform.SetParent(menuContainer, false);

                UnityEngine.UI.LayoutElement le = btnGo.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 62f;
                le.minHeight = 58f;

                Sprite initialSprite = i == 0 ? uiSkin.ButtonPrimaryCyan : uiSkin.ButtonNormal;
                UnityEngine.UI.Image bg = AddSlicedImage(btnGo, initialSprite != null ? initialSprite : whiteSprite, Color.white, raycast: true);
                UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                LoginPointerHoverNotifier hover = btnGo.AddComponent<LoginPointerHoverNotifier>();
                hover.MenuIndex = i;

                RectTransform stripeRect = CreateAnchoredRect(btnGo.transform, "FocusStripe",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(3f, 0f), new Vector2(4f, -10f));
                UnityEngine.UI.Image stripeImg = AddImage(stripeRect.gameObject, whiteSprite, i == 0 ? UiV2Palette.Cyan : UiV2Palette.InnerLine, raycast: false);

                UnityEngine.UI.Text idxText = CreateText(btnGo.transform, "IndexText", font, menuDefs[i].idx, 16,
                    i == 0 ? UiV2Palette.Cyan : UiV2Palette.Muted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(22f, 0f), new Vector2(62f, 0f));

                UnityEngine.UI.Text titleText = CreateText(btnGo.transform, "TitleText", font, menuDefs[i].title, 24,
                    UiV2Palette.Ink, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(68f, 0f), new Vector2(-168f, 0f));

                UnityEngine.UI.Text tagText = CreateText(btnGo.transform, "TagText", font, menuDefs[i].tag, 14,
                    i == 0 ? UiV2Palette.Cyan : UiV2Palette.Muted, TextAnchor.MiddleRight,
                    new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-172f, 0f), new Vector2(-18f, 0f));
                tagText.horizontalOverflow = HorizontalWrapMode.Overflow;

                SerializedProperty elem = menuArr.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("Button").objectReferenceValue = btn;
                elem.FindPropertyRelative("Background").objectReferenceValue = bg;
                elem.FindPropertyRelative("FocusStripe").objectReferenceValue = stripeImg;
                elem.FindPropertyRelative("IndexText").objectReferenceValue = idxText;
                elem.FindPropertyRelative("TitleText").objectReferenceValue = titleText;
                elem.FindPropertyRelative("TagText").objectReferenceValue = tagText;
                elem.FindPropertyRelative("HoverNotifier").objectReferenceValue = hover;
            }

            // Bottom Footer Bar
            RectTransform footer = CreateAnchoredRect(rail, "RailFooter",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(-52f, 46f));

            RectTransform footDiv = CreateAnchoredRect(footer, "FooterDivider",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 1f));
            AddImage(footDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            CreateText(footer, "BuildVersionText", font, "V0.3-ISO · 2.5D 原型", 14, UiV2Palette.Muted, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0.52f, 1f), new Vector2(0f, 0f), new Vector2(0f, -6f));
            CreateText(footer, "NavHintText", font, "[↑↓/WS]  [Enter]  [Esc]", 14, UiV2Palette.Muted, TextAnchor.MiddleRight,
                new Vector2(0.48f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, -6f));

            so.FindProperty("hubRailGroup").objectReferenceValue = railGroup;
            so.FindProperty("hubRailRect").objectReferenceValue = rail;
            so.FindProperty("hubRailShownX").floatValue = 36f;
            so.FindProperty("hubRailHiddenX").floatValue = -560f;
        }

        private static void BuildLiveStatusChip(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform chip = CreateAnchoredRect(root, "LiveFacilityChip",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-36f, 48f), new Vector2(452f, 44f));
            CanvasGroup chipGroup = chip.gameObject.AddComponent<CanvasGroup>();

            AddImage(chip.gameObject, whiteSprite, new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.82f), raycast: false);
            AddBorderLines(chip, new Color(UiV2Palette.SteelBorder.r, UiV2Palette.SteelBorder.g, UiV2Palette.SteelBorder.b, 0.60f), 1.5f, whiteSprite);

            (string label, Color col, float x)[] items =
            {
                ("C1 监视中", UiV2Palette.ReleasingAmber, 20f),
                ("J1 线路连通", UiV2Palette.Cyan, 162f),
                ("D1 门禁锁定", UiV2Palette.AuthorizedBlue, 312f)
            };

            for (int i = 0; i < items.Length; i++)
            {
                RectTransform dot = CreateAnchoredRect(chip, "Dot_" + i,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(items[i].x, 0f), new Vector2(8f, 8f));
                AddImage(dot.gameObject, whiteSprite, items[i].col, raycast: false);

                CreateText(chip, "ChipLabel_" + i, font, items[i].label, 15, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(items[i].x + 16f, 0f), new Vector2(items[i].x + 136f, 0f));
            }

            so.FindProperty("liveStatusChipGroup").objectReferenceValue = chipGroup;
        }

        private static void BuildRightWorkspacePanel(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            // Responsive right ~60% slot: left = 584px, right = 36px (at 1600x900 => 980x780)
            RectTransform wsContainer = CreateStretchRect(root, "Stage2_WorkspaceSlot", 584f, 36f, 72f, 48f);
            RectTransform ws = CreateStretchRect(wsContainer, "Stage2_WorkspacePanel", 0f, 0f, 0f, 0f);
            CanvasGroup wsGroup = ws.gameObject.AddComponent<CanvasGroup>();

            RectTransform backingRect = CreateStretchRect(ws, "WorkspaceBacking", 2f, 2f, 2f, 2f);
            UnityEngine.UI.Image backingImg = AddImage(backingRect.gameObject, whiteSprite,
                new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.88f), raycast: true);

            RectTransform frameRect = CreateStretchRect(ws, "WorkspaceFrame", 0f, 0f, 0f, 0f);
            UnityEngine.UI.Image frameImg = AddSlicedImage(frameRect.gameObject, uiSkin.PanelTacticalMain, new Color(1f, 1f, 1f, 0.94f), raycast: false);

            // Workspace Header
            RectTransform head = CreateAnchoredRect(ws, "WorkspaceHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -20f), new Vector2(-56f, 64f));

            UnityEngine.UI.Text wsTitle = CreateText(head, "WorkspaceTitle", font, "区域选择", 28, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 8f), new Vector2(260f, 0f));

            UnityEngine.UI.Text wsSub = CreateText(head, "WorkspaceSubtitle", font, "// FACILITY SECTORS (6)", 15, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(256f, 6f), new Vector2(-148f, 0f));

            RectTransform closeBtnRect = CreateAnchoredRect(head, "WorkspaceCloseButton",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 4f), new Vector2(130f, 38f));
            UnityEngine.UI.Image closeImg = AddSlicedImage(closeBtnRect.gameObject, uiSkin.ButtonNormal, Color.white, raycast: true);
            UnityEngine.UI.Button closeBtn = closeBtnRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            CreateText(closeBtnRect, "CloseLabel", font, "ESC 收起", 16, UiV2Palette.Muted, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform headDiv = CreateAnchoredRect(head, "HeaderDivider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 2f));
            AddImage(headDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            // Workspace Body Container
            RectTransform body = CreateStretchRect(ws, "WorkspaceBody", 28f, 28f, 100f, 26f);

            GameObject sectorRoot = BuildSectorSelectPanel(body, uiSkin, font, whiteSprite, so);
            GameObject briefingRoot = BuildOpsBriefingPanel(body, uiSkin, font, whiteSprite);
            GameObject settingsRoot = BuildSystemSettingsPanel(body, uiSkin, font, whiteSprite, so);
            GameObject exitRoot = BuildExitConfirmPanel(body, uiSkin, font, whiteSprite, so);

            so.FindProperty("workspaceGroup").objectReferenceValue = wsGroup;
            so.FindProperty("workspaceRect").objectReferenceValue = ws;
            so.FindProperty("workspaceShownX").floatValue = 0f;
            so.FindProperty("workspaceHiddenOffsetX").floatValue = 32f;
            so.FindProperty("workspaceFrameImage").objectReferenceValue = frameImg;
            so.FindProperty("workspaceBackingImage").objectReferenceValue = backingImg;
            so.FindProperty("workspaceTitleText").objectReferenceValue = wsTitle;
            so.FindProperty("workspaceSubtitleText").objectReferenceValue = wsSub;
            so.FindProperty("workspaceCloseButton").objectReferenceValue = closeBtn;
            so.FindProperty("sectorPanelRoot").objectReferenceValue = sectorRoot;
            so.FindProperty("briefingPanelRoot").objectReferenceValue = briefingRoot;
            so.FindProperty("settingsPanelRoot").objectReferenceValue = settingsRoot;
            so.FindProperty("exitPanelRoot").objectReferenceValue = exitRoot;
        }

        private static GameObject BuildSectorSelectPanel(Transform body, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform panel = CreateStretchRect(body, "SectorSelectPanel", 0f, 0f, 0f, 0f);

            // 2x3 Grid (3 columns x 2 rows)
            RectTransform gridRect = CreateAnchoredRect(panel, "SectorGrid",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 430f));

            UnityEngine.UI.GridLayoutGroup grid = gridRect.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.cellSize = new Vector2(294f, 198f);
            grid.spacing = new Vector2(17f, 18f);
            grid.childAlignment = TextAnchor.UpperCenter;

            LoginSectorInfo[] sectors = LoginSectorCatalog.Sectors;
            SerializedProperty cardsProp = so.FindProperty("sectorCards");
            cardsProp.arraySize = sectors.Length;

            for (int i = 0; i < sectors.Length; i++)
            {
                LoginSectorInfo info = sectors[i];
                var cardGo = new GameObject($"SectorCard_{info.Id}", typeof(RectTransform));
                cardGo.transform.SetParent(gridRect, false);

                UnityEngine.UI.Image bg = AddSlicedImage(cardGo, uiSkin.PanelSubCard, Color.white, raycast: true);
                UnityEngine.UI.Button btn = cardGo.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

                RectTransform topStrip = CreateAnchoredRect(cardGo.transform, "TopBorder",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(-4f, 3f));
                UnityEngine.UI.Image stripImg = AddImage(topStrip.gameObject, whiteSprite,
                    info.IsPlayable ? UiV2Palette.Cyan : UiV2Palette.InnerLine, raycast: false);

                UnityEngine.UI.Text codeTxt = CreateText(cardGo.transform, "SectorCode", font, info.Id, 16,
                    info.IsPlayable ? UiV2Palette.Cyan : UiV2Palette.Muted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(18f, -46f), new Vector2(0f, -16f));

                RectTransform badgeRect = CreateAnchoredRect(cardGo.transform, "StatusBadge",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-16f, -18f), new Vector2(114f, 26f));
                UnityEngine.UI.Image badgeBg = AddImage(badgeRect.gameObject, whiteSprite,
                    info.IsPlayable
                        ? new Color(UiV2Palette.AuthorizedBlue.r, UiV2Palette.AuthorizedBlue.g, UiV2Palette.AuthorizedBlue.b, 0.24f)
                        : new Color(UiV2Palette.OfflineGray.r, UiV2Palette.OfflineGray.g, UiV2Palette.OfflineGray.b, 0.24f),
                    raycast: false);
                UnityEngine.UI.Text badgeTxt = CreateText(badgeRect, "BadgeText", font, info.BadgeText, 14,
                    info.IsPlayable ? UiV2Palette.Cyan : UiV2Palette.Muted, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                UnityEngine.UI.Text nameTxt = CreateText(cardGo.transform, "SectorName", font, info.Name, 24,
                    info.IsPlayable ? UiV2Palette.Ink : UiV2Palette.Muted, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -104f), new Vector2(-18f, -58f));

                UnityEngine.UI.Text mechTxt = CreateText(cardGo.transform, "SectorMech", font, info.Mechanics, 16,
                    UiV2Palette.Muted, TextAnchor.UpperLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 18f), new Vector2(-18f, -112f));
                mechTxt.lineSpacing = 1.3f;

                SerializedProperty elem = cardsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("SectorId").stringValue = info.Id;
                elem.FindPropertyRelative("Button").objectReferenceValue = btn;
                elem.FindPropertyRelative("Background").objectReferenceValue = bg;
                elem.FindPropertyRelative("BorderHighlight").objectReferenceValue = stripImg;
                elem.FindPropertyRelative("CodeText").objectReferenceValue = codeTxt;
                elem.FindPropertyRelative("BadgeText").objectReferenceValue = badgeTxt;
                elem.FindPropertyRelative("BadgeBackground").objectReferenceValue = badgeBg;
                elem.FindPropertyRelative("NameText").objectReferenceValue = nameTxt;
                elem.FindPropertyRelative("MechanicsText").objectReferenceValue = mechTxt;
            }

            // Bottom Detail Card + Launch Button
            RectTransform detailCard = CreateAnchoredRect(panel, "SectorDetailCard",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 186f));
            AddImage(detailCard.gameObject, whiteSprite, new Color(UiV2Palette.PanelSecondary.r, UiV2Palette.PanelSecondary.g, UiV2Palette.PanelSecondary.b, 0.94f), raycast: false);
            AddBorderLines(detailCard, UiV2Palette.InnerLine, 1.5f, whiteSprite);

            UnityEngine.UI.Text detailTitle = CreateText(detailCard, "DetailTitle", font, "SEC-03 · 隔离作业", 22, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -54f), new Vector2(-236f, -18f));
            UnityEngine.UI.Text detailDesc = CreateText(detailCard, "DetailDesc", font, "", 18, UiV2Palette.Muted, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 18f), new Vector2(-236f, -62f));
            detailDesc.lineSpacing = 1.4f;

            RectTransform launchBtnRect = CreateAnchoredRect(detailCard, "LaunchSectorButton",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(192f, 56f));
            UnityEngine.UI.Image launchImg = AddSlicedImage(launchBtnRect.gameObject, uiSkin.ButtonPrimaryCyan, Color.white, raycast: true);
            UnityEngine.UI.Button launchBtn = launchBtnRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            launchBtn.targetGraphic = launchImg;
            launchBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            UnityEngine.UI.Text launchText = CreateText(launchBtnRect, "LaunchLabel", font, "接入该区域", 20, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            so.FindProperty("sectorDetailTitleText").objectReferenceValue = detailTitle;
            so.FindProperty("sectorDetailDescText").objectReferenceValue = detailDesc;
            so.FindProperty("sectorLaunchButton").objectReferenceValue = launchBtn;
            so.FindProperty("sectorLaunchButtonImage").objectReferenceValue = launchImg;
            so.FindProperty("sectorLaunchButtonText").objectReferenceValue = launchText;

            return panel.gameObject;
        }

        private static GameObject BuildOpsBriefingPanel(Transform body, UiSkinSet uiSkin, Font font, Sprite whiteSprite)
        {
            RectTransform panel = CreateStretchRect(body, "OpsBriefingPanel", 0f, 0f, 0f, 0f);

            // Left Column: Key Bindings (47%)
            RectTransform leftCol = CreateAnchoredRect(panel, "ControlsColumn",
                new Vector2(0f, 0f), new Vector2(0.47f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero);
            AddSlicedImage(leftCol.gameObject, uiSkin.PanelSubCard, new Color(1f, 1f, 1f, 0.88f), raycast: false);
            AddBorderLines(leftCol, UiV2Palette.InnerLine, 1f, whiteSprite);

            CreateText(leftCol, "ControlsHeading", font, "键位操作  //  CONTROLS", 19, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -54f), new Vector2(-22f, -16f));
            RectTransform cDiv = CreateAnchoredRect(leftCol, "ControlsDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(-44f, 1f));
            AddImage(cDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            RectTransform keyList = CreateStretchRect(leftCol, "KeyBindingList", 22f, 22f, 76f, 22f);
            UnityEngine.UI.VerticalLayoutGroup keyVlg = keyList.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            keyVlg.spacing = 14f;
            keyVlg.childControlWidth = true;
            keyVlg.childControlHeight = true;
            keyVlg.childForceExpandWidth = true;
            keyVlg.childForceExpandHeight = false;

            LoginControlBinding[] bindings = LoginSectorCatalog.ControlBindings;
            for (int i = 0; i < bindings.Length; i++)
            {
                var rowGo = new GameObject("KeyRow_" + i, typeof(RectTransform));
                rowGo.transform.SetParent(keyList, false);
                UnityEngine.UI.LayoutElement le = rowGo.AddComponent<UnityEngine.UI.LayoutElement>();
                le.preferredHeight = 68f;

                AddImage(rowGo, whiteSprite, new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.65f), raycast: false);
                AddBorderLines((RectTransform)rowGo.transform, UiV2Palette.InnerLine, 1f, whiteSprite);

                CreateText(rowGo.transform, "ActionLabel", font, bindings[i].ActionLabel, 18, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-156f, 0f));

                RectTransform capRect = CreateAnchoredRect(rowGo.transform, "KeyCap",
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-14f, 0f), new Vector2(138f, 36f));
                AddImage(capRect.gameObject, whiteSprite, UiV2Palette.PanelSecondary, raycast: false);
                AddBorderLines(capRect, UiV2Palette.SteelBorder, 1.2f, whiteSprite);
                CreateText(capRect, "KeyCapText", font, bindings[i].KeyCap, 16, UiV2Palette.Cyan, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }

            // Right Column: Core Rules (51%)
            RectTransform rightCol = CreateAnchoredRect(panel, "RulesColumn",
                new Vector2(0.49f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                Vector2.zero, Vector2.zero);
            AddSlicedImage(rightCol.gameObject, uiSkin.PanelSubCard, new Color(1f, 1f, 1f, 0.88f), raycast: false);
            AddBorderLines(rightCol, UiV2Palette.InnerLine, 1f, whiteSprite);

            CreateText(rightCol, "RulesHeading", font, "三大核心机制  //  CORE RULES", 19, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -54f), new Vector2(-22f, -16f));
            RectTransform rDiv = CreateAnchoredRect(rightCol, "RulesDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(-44f, 1f));
            AddImage(rDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            RectTransform ruleList = CreateStretchRect(rightCol, "CoreRuleList", 22f, 22f, 76f, 22f);
            UnityEngine.UI.VerticalLayoutGroup ruleVlg = ruleList.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            ruleVlg.spacing = 18f;
            ruleVlg.childControlWidth = true;
            ruleVlg.childControlHeight = true;
            ruleVlg.childForceExpandWidth = true;
            ruleVlg.childForceExpandHeight = true;

            LoginCoreRule[] rules = LoginSectorCatalog.CoreRules;
            for (int i = 0; i < rules.Length; i++)
            {
                Color accent = rules[i].Severity == LoginRuleSeverity.Alert
                    ? UiV2Palette.AlertRed
                    : (rules[i].Severity == LoginRuleSeverity.Warning ? UiV2Palette.ReleasingAmber : UiV2Palette.AuthorizedBlue);

                var cardGo = new GameObject("RuleCard_" + i, typeof(RectTransform));
                cardGo.transform.SetParent(ruleList, false);
                AddImage(cardGo, whiteSprite, new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.78f), raycast: false);
                AddBorderLines((RectTransform)cardGo.transform, UiV2Palette.InnerLine, 1f, whiteSprite);

                RectTransform stripe = CreateAnchoredRect(cardGo.transform, "AccentStripe",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(4f, 0f));
                AddImage(stripe.gameObject, whiteSprite, accent, raycast: false);

                CreateText(cardGo.transform, "RuleTitle", font, $"0{i + 1}  {rules[i].Title}", 21, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -54f), new Vector2(-18f, -14f));
                UnityEngine.UI.Text summary = CreateText(cardGo.transform, "RuleBody", font, rules[i].Summary, 18, UiV2Palette.Muted, TextAnchor.UpperLeft,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(20f, 16f), new Vector2(-18f, -60f));
                summary.lineSpacing = 1.4f;
            }

            return panel.gameObject;
        }

        private static GameObject BuildSystemSettingsPanel(Transform body, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform panel = CreateStretchRect(body, "SystemSettingsPanel", 0f, 0f, 0f, 0f);

            RectTransform rowsRoot = CreateAnchoredRect(panel, "SettingsRows",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 470f));

            UnityEngine.UI.VerticalLayoutGroup vlg = rowsRoot.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            CreateSliderRow(rowsRoot, "MasterVolumeRow", "主音量", uiSkin, font, whiteSprite, out UnityEngine.UI.Slider masterSlider, out UnityEngine.UI.Text masterVal);
            CreateSliderRow(rowsRoot, "BgmVolumeRow", "环境音乐", uiSkin, font, whiteSprite, out UnityEngine.UI.Slider bgmSlider, out UnityEngine.UI.Text bgmVal);
            CreateSliderRow(rowsRoot, "SfxVolumeRow", "界面与设备音效", uiSkin, font, whiteSprite, out UnityEngine.UI.Slider sfxSlider, out UnityEngine.UI.Text sfxVal);

            CreateSegmentedRow(rowsRoot, "DisplayModeRow", "显示模式", LoginSettingsStore.DisplayModeLabels, uiSkin, font, whiteSprite, out LoginSegmentedButtonView[] dispViews);

            string[] resLabels = new string[LoginSettingsStore.ResolutionOptions.Length];
            for (int i = 0; i < resLabels.Length; i++) resLabels[i] = LoginSettingsStore.ResolutionOptions[i].Label;
            CreateSegmentedRow(rowsRoot, "ResolutionRow", "参考分辨率", resLabels, uiSkin, font, whiteSprite, out LoginSegmentedButtonView[] resViews);

            // Footer
            RectTransform footer = CreateAnchoredRect(panel, "SettingsFooter",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 68f));
            RectTransform fDiv = CreateAnchoredRect(footer, "FooterDivider", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 1f));
            AddImage(fDiv.gameObject, whiteSprite, UiV2Palette.InnerLine, raycast: false);

            UnityEngine.UI.Text toastText = CreateText(footer, "SettingsToast", font, "就绪 · 修改即时生效并保存至本地配置", 16, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(4f, 0f), new Vector2(-360f, -6f));

            RectTransform resetRect = CreateAnchoredRect(footer, "ResetDefaultsButton",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-194f, -3f), new Vector2(150f, 46f));
            UnityEngine.UI.Image resetImg = AddSlicedImage(resetRect.gameObject, uiSkin.ButtonNormal, Color.white, raycast: true);
            UnityEngine.UI.Button resetBtn = resetRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            resetBtn.targetGraphic = resetImg;
            resetBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            CreateText(resetRect, "ResetLabel", font, "恢复默认", 18, UiV2Palette.Muted, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform applyRect = CreateAnchoredRect(footer, "ApplySettingsButton",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, -3f), new Vector2(178f, 46f));
            UnityEngine.UI.Image applyImg = AddSlicedImage(applyRect.gameObject, uiSkin.ButtonPrimaryCyan, Color.white, raycast: true);
            UnityEngine.UI.Button applyBtn = applyRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            applyBtn.targetGraphic = applyImg;
            applyBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            CreateText(applyRect, "ApplyLabel", font, "应用显示设置", 18, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            so.FindProperty("masterVolumeSlider").objectReferenceValue = masterSlider;
            so.FindProperty("masterVolumeValueText").objectReferenceValue = masterVal;
            so.FindProperty("bgmVolumeSlider").objectReferenceValue = bgmSlider;
            so.FindProperty("bgmVolumeValueText").objectReferenceValue = bgmVal;
            so.FindProperty("sfxVolumeSlider").objectReferenceValue = sfxSlider;
            so.FindProperty("sfxVolumeValueText").objectReferenceValue = sfxVal;
            WriteSegmentedViews(so.FindProperty("displayModeButtons"), dispViews);
            WriteSegmentedViews(so.FindProperty("resolutionButtons"), resViews);
            so.FindProperty("settingsApplyButton").objectReferenceValue = applyBtn;
            so.FindProperty("settingsResetButton").objectReferenceValue = resetBtn;
            so.FindProperty("settingsToastText").objectReferenceValue = toastText;

            return panel.gameObject;
        }

        private static GameObject BuildExitConfirmPanel(Transform body, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform panel = CreateStretchRect(body, "ExitConfirmPanel", 0f, 0f, 0f, 0f);

            RectTransform box = CreateAnchoredRect(panel, "ExitConfirmCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 16f), new Vector2(640f, 340f));
            AddImage(box.gameObject, whiteSprite, new Color(UiV2Palette.ModalAlertBase.r, UiV2Palette.ModalAlertBase.g, UiV2Palette.ModalAlertBase.b, 0.78f), raycast: false);
            AddBorderLines(box, new Color(UiV2Palette.AlertRed.r, UiV2Palette.AlertRed.g, UiV2Palette.AlertRed.b, 0.65f), 2f, whiteSprite);

            // Alert Icon
            RectTransform iconBox = CreateAnchoredRect(box, "AlertIcon",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(64f, 64f));
            AddImage(iconBox.gameObject, whiteSprite, new Color(UiV2Palette.AlertRed.r, UiV2Palette.AlertRed.g, UiV2Palette.AlertRed.b, 0.14f), raycast: false);
            AddBorderLines(iconBox, UiV2Palette.AlertRed, 2f, whiteSprite);
            CreateText(iconBox, "AlertGlyph", font, "!", 34, UiV2Palette.AlertRed, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            CreateText(box, "ConfirmQuestion", font, "确认断开与设施维护终端的连接并退出程序？", 24, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -162f), new Vector2(-28f, -116f));

            CreateText(box, "ConfirmSubNote", font, "本地系统设置已保存，随时可重新接入设施继续任务。", 17, UiV2Palette.Muted, TextAnchor.MiddleCenter,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -204f), new Vector2(-28f, -166f));

            // Buttons
            RectTransform cancelRect = CreateAnchoredRect(box, "ExitCancelButton",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-14f, 54f), new Vector2(188f, 52f));
            UnityEngine.UI.Image cancelImg = AddSlicedImage(cancelRect.gameObject, uiSkin.ButtonNormal, Color.white, raycast: true);
            UnityEngine.UI.Button cancelBtn = cancelRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            cancelBtn.targetGraphic = cancelImg;
            cancelBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            CreateText(cancelRect, "CancelLabel", font, "取消 (ESC)", 19, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            RectTransform confirmRect = CreateAnchoredRect(box, "ExitConfirmButton",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 54f), new Vector2(188f, 52f));
            UnityEngine.UI.Image confirmImg = AddSlicedImage(confirmRect.gameObject, uiSkin.ButtonDangerRed, Color.white, raycast: true);
            UnityEngine.UI.Button confirmBtn = confirmRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            confirmBtn.targetGraphic = confirmImg;
            confirmBtn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            CreateText(confirmRect, "ConfirmLabel", font, "确认断开", 19, UiV2Palette.Ink, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            UnityEngine.UI.Text feedback = CreateText(box, "ExitFeedbackText", font, string.Empty, 15, new Color32(255, 160, 162, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, 12f), new Vector2(-24f, 42f));

            so.FindProperty("exitCancelButton").objectReferenceValue = cancelBtn;
            so.FindProperty("exitConfirmButton").objectReferenceValue = confirmBtn;
            so.FindProperty("exitFeedbackText").objectReferenceValue = feedback;

            return panel.gameObject;
        }

        private static void BuildHandshakeOverlay(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform overlay = CreateStretchRect(root, "Transition_Handshake", 0f, 0f, 0f, 0f);
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            AddImage(overlay.gameObject, whiteSprite, new Color(0.03f, 0.055f, 0.085f, 0.62f), raycast: true);

            RectTransform box = CreateAnchoredRect(overlay, "HandshakeBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(490f, 124f));
            AddImage(box.gameObject, whiteSprite, new Color(UiV2Palette.PanelBase.r, UiV2Palette.PanelBase.g, UiV2Palette.PanelBase.b, 0.96f), raycast: false);
            AddBorderLines(box, UiV2Palette.Cyan, 1.5f, whiteSprite);

            UnityEngine.UI.Text statusText = CreateText(box, "HandshakeStatus", font, "HANDSHAKE // 正在校验维护终端密钥...", 18, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -58f), new Vector2(-24f, -20f));

            RectTransform track = CreateAnchoredRect(box, "ProgressTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(-48f, 14f));
            AddSlicedImage(track.gameObject, uiSkin.ProgressTrack != null ? uiSkin.ProgressTrack : whiteSprite, Color.white, raycast: false);

            RectTransform fillRect = CreateStretchRect(track, "ProgressFill", 2f, 2f, 2f, 2f);
            UnityEngine.UI.Image fillImg = AddImage(fillRect.gameObject, uiSkin.ProgressFillCyan != null ? uiSkin.ProgressFillCyan : whiteSprite, Color.white, raycast: false);
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;

            so.FindProperty("handshakeGroup").objectReferenceValue = group;
            so.FindProperty("handshakeProgressFill").objectReferenceValue = fillImg;
            so.FindProperty("handshakeStatusText").objectReferenceValue = statusText;
        }

        private static void BuildEnterFacilityOverlay(Transform root, UiSkinSet uiSkin, Font font, Sprite whiteSprite, SerializedObject so)
        {
            RectTransform overlay = CreateStretchRect(root, "Transition_EnterFacility", 0f, 0f, 0f, 0f);
            CanvasGroup group = overlay.gameObject.AddComponent<CanvasGroup>();
            AddImage(overlay.gameObject, whiteSprite, new Color(0.025f, 0.045f, 0.07f, 0.94f), raycast: true);

            RectTransform box = CreateAnchoredRect(overlay, "EnterFacilityBox",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(580f, 224f));
            AddImage(box.gameObject, whiteSprite, UiV2Palette.PanelBase, raycast: false);
            AddBorderLines(box, UiV2Palette.Cyan, 1.5f, whiteSprite);

            UnityEngine.UI.Text title = CreateText(box, "EnterTargetTitle", font, "正在接入 SEC-03 · 隔离作业", 24, UiV2Palette.Cyan, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -60f), new Vector2(-28f, -20f));

            UnityEngine.UI.Text log = CreateText(box, "EnterLogText", font, "[0.05s] 校验本地维护密钥 ... PASS", 17, UiV2Palette.Muted, TextAnchor.UpperLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(28f, 52f), new Vector2(-28f, -70f));
            log.lineSpacing = 1.45f;

            RectTransform track = CreateAnchoredRect(box, "EnterProgressTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-56f, 14f));
            AddSlicedImage(track.gameObject, uiSkin.ProgressTrack != null ? uiSkin.ProgressTrack : whiteSprite, Color.white, raycast: false);

            RectTransform fillRect = CreateStretchRect(track, "EnterProgressFill", 2f, 2f, 2f, 2f);
            UnityEngine.UI.Image fillImg = AddImage(fillRect.gameObject, uiSkin.ProgressFillCyan != null ? uiSkin.ProgressFillCyan : whiteSprite, Color.white, raycast: false);
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            fillImg.fillAmount = 0f;

            so.FindProperty("enterOverlayGroup").objectReferenceValue = group;
            so.FindProperty("enterTargetTitleText").objectReferenceValue = title;
            so.FindProperty("enterLogText").objectReferenceValue = log;
            so.FindProperty("enterProgressFill").objectReferenceValue = fillImg;
        }

        private static void CreateSliderRow(
            Transform parent, string name, string label, UiSkinSet uiSkin, Font font, Sprite whiteSprite,
            out UnityEngine.UI.Slider slider, out UnityEngine.UI.Text valueText)
        {
            var rowGo = new GameObject(name, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            UnityEngine.UI.LayoutElement le = rowGo.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 72f;

            AddImage(rowGo, whiteSprite, new Color(UiV2Palette.PanelSubCard.r, UiV2Palette.PanelSubCard.g, UiV2Palette.PanelSubCard.b, 0.85f), raycast: false);
            AddBorderLines((RectTransform)rowGo.transform, UiV2Palette.InnerLine, 1f, whiteSprite);

            CreateText(rowGo.transform, "RowLabel", font, label, 20, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(22f, 0f), new Vector2(212f, 0f));

            // Slider
            RectTransform sliderRect = CreateAnchoredRect(rowGo.transform, "Slider",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            sliderRect.offsetMin = new Vector2(220f, -16f);
            sliderRect.offsetMax = new Vector2(-106f, 16f);

            slider = sliderRect.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.minValue = 0f;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };

            RectTransform bgRect = CreateAnchoredRect(sliderRect, "Background",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 12f));
            AddSlicedImage(bgRect.gameObject, uiSkin.ProgressTrack != null ? uiSkin.ProgressTrack : whiteSprite, Color.white, raycast: true);

            RectTransform fillArea = CreateAnchoredRect(sliderRect, "FillArea",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-8f, 10f));
            RectTransform fillRect = CreateStretchRect(fillArea, "Fill", 0f, 0f, 0f, 0f);
            AddImage(fillRect.gameObject, uiSkin.ProgressFillCyan != null ? uiSkin.ProgressFillCyan : whiteSprite, Color.white, raycast: false);

            RectTransform handleArea = CreateStretchRect(sliderRect, "HandleSlideArea", 10f, 10f, 0f, 0f);
            RectTransform handleRect = CreateAnchoredRect(handleArea, "Handle",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(18f, 28f));
            UnityEngine.UI.Image handleImg = AddImage(handleRect.gameObject, whiteSprite, UiV2Palette.Cyan, raycast: true);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImg;

            valueText = CreateText(rowGo.transform, "ValueText", font, "80%", 20, UiV2Palette.Cyan, TextAnchor.MiddleRight,
                new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-96f, 0f), new Vector2(-22f, 0f));
        }

        private static void CreateSegmentedRow(
            Transform parent, string name, string label, string[] options, UiSkinSet uiSkin, Font font, Sprite whiteSprite,
            out LoginSegmentedButtonView[] views)
        {
            var rowGo = new GameObject(name, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            UnityEngine.UI.LayoutElement le = rowGo.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 76f;

            AddImage(rowGo, whiteSprite, new Color(UiV2Palette.PanelSubCard.r, UiV2Palette.PanelSubCard.g, UiV2Palette.PanelSubCard.b, 0.85f), raycast: false);
            AddBorderLines((RectTransform)rowGo.transform, UiV2Palette.InnerLine, 1f, whiteSprite);

            CreateText(rowGo.transform, "RowLabel", font, label, 20, UiV2Palette.Ink, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(22f, 0f), new Vector2(212f, 0f));

            RectTransform btnGroup = CreateStretchRect(rowGo.transform, "OptionButtons", 220f, 22f, 15f, 15f);
            UnityEngine.UI.HorizontalLayoutGroup hlg = btnGroup.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            views = new LoginSegmentedButtonView[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                var optGo = new GameObject("Option_" + i, typeof(RectTransform));
                optGo.transform.SetParent(btnGroup, false);
                UnityEngine.UI.Image bg = AddSlicedImage(optGo, uiSkin.ButtonNormal, Color.white, raycast: true);
                UnityEngine.UI.Button btn = optGo.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bg;
                btn.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                UnityEngine.UI.Text lbl = CreateText(optGo.transform, "Label", font, options[i], 18, UiV2Palette.Muted, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

                views[i] = new LoginSegmentedButtonView
                {
                    Button = btn,
                    Background = bg,
                    Label = lbl
                };
            }
        }

        private static void WriteSegmentedViews(SerializedProperty prop, LoginSegmentedButtonView[] views)
        {
            prop.arraySize = views.Length;
            for (int i = 0; i < views.Length; i++)
            {
                SerializedProperty elem = prop.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("Button").objectReferenceValue = views[i].Button;
                elem.FindPropertyRelative("Background").objectReferenceValue = views[i].Background;
                elem.FindPropertyRelative("Label").objectReferenceValue = views[i].Label;
            }
        }

        private static void CreateCornerBracket(
            Transform parent, string name, Vector2 cornerAnchor, float dirX, float dirY, Color color, Sprite whiteSprite)
        {
            RectTransform holder = CreateAnchoredRect(parent, name, cornerAnchor, cornerAnchor, cornerAnchor, Vector2.zero, new Vector2(28f, 28f));

            RectTransform horiz = CreateAnchoredRect(holder, "H",
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                Vector2.zero, new Vector2(28f, 2f));
            AddImage(horiz.gameObject, whiteSprite, color, raycast: false);

            RectTransform vert = CreateAnchoredRect(holder, "V",
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                new Vector2(dirX > 0 ? 0f : 1f, dirY < 0 ? 1f : 0f),
                Vector2.zero, new Vector2(2f, 28f));
            AddImage(vert.gameObject, whiteSprite, color, raycast: false);
        }

        private static void AddBorderLines(RectTransform parent, Color color, float thickness, Sprite whiteSprite)
        {
            CreateEdgeLine(parent, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, thickness), color, whiteSprite);
            CreateEdgeLine(parent, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, thickness), color, whiteSprite);
            CreateEdgeLine(parent, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(thickness, 0f), color, whiteSprite);
            CreateEdgeLine(parent, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(thickness, 0f), color, whiteSprite);
        }

        private static void CreateEdgeLine(
            RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 sizeDelta, Color color, Sprite whiteSprite)
        {
            RectTransform rt = CreateAnchoredRect(parent, name, min, max, pivot, Vector2.zero, sizeDelta);
            AddImage(rt.gameObject, whiteSprite, color, raycast: false);
        }

        private static RectTransform CreateStretchRect(Transform parent, string name, float left, float right, float top, float bottom)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private static RectTransform CreateAnchoredRect(
            Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return rt;
        }

        private static UnityEngine.UI.Image CreateStretchImage(Transform parent, string name, Sprite sprite, Color color, bool raycast)
        {
            RectTransform rt = CreateStretchRect(parent, name, 0f, 0f, 0f, 0f);
            return AddImage(rt.gameObject, sprite, color, raycast);
        }

        private static UnityEngine.UI.Image AddImage(GameObject go, Sprite sprite, Color color, bool raycast)
        {
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static UnityEngine.UI.Image AddSlicedImage(GameObject go, Sprite sprite, Color color, bool raycast)
        {
            UnityEngine.UI.Image img = AddImage(go, sprite, color, raycast);
            if (sprite != null && sprite.border.sqrMagnitude > 0.01f)
            {
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2f;
            }
            return img;
        }

        private static UnityEngine.UI.Text CreateText(
            Transform parent, string name, Font font, string content, int fontSize, Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Text));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            UnityEngine.UI.Text txt = go.GetComponent<UnityEngine.UI.Text>();
            txt.font = font;
            txt.fontStyle = FontStyle.Normal;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = alignment;
            txt.text = content;
            txt.raycastTarget = false;
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        private static void UpdateBuildSettingsOrder()
        {
            var ordered = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(LoginScenePath, true),
                new EditorBuildSettingsScene(PrototypeScenePath, true)
            };

            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                string path = existing[i].path;
                if (string.IsNullOrEmpty(path)) continue;
                if (string.Equals(path, LoginScenePath, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(path, PrototypeScenePath, StringComparison.OrdinalIgnoreCase)) continue;
                ordered.Add(existing[i]);
            }

            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
