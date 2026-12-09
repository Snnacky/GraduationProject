using System;
using AccessMaze;
using IsometricPrototype.Login;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IsometricPrototype.Tests
{
    public sealed class LoginTerminalTests
    {
        private const string LoginScenePath = "Assets/IsometricPrototype/Scenes/LoginScene.unity";
        private const string PrototypeScenePath = "Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity";
        private const string TestPrefsPrefix = "AccessMaze.UnitTest.LoginSettings.";

        [TearDown]
        public void TearDown()
        {
            LoginSettingsStore.DeleteKeys(TestPrefsPrefix);
        }

        [Test]
        public void SectorCatalog_HasSixSectors_AndOnlySec03IsPlayableDemo()
        {
            Assert.AreEqual(6, LoginSectorCatalog.Sectors.Length);
            Assert.AreEqual(1, LoginSectorCatalog.PlayableCount);

            Assert.AreEqual("SEC-01", LoginSectorCatalog.Sectors[0].Id);
            Assert.AreEqual("借来的钥匙", LoginSectorCatalog.Sectors[0].Name);
            Assert.IsFalse(LoginSectorCatalog.Sectors[0].IsPlayable);

            LoginSectorInfo sec03 = LoginSectorCatalog.FindSector("SEC-03");
            Assert.AreEqual("SEC-03", sec03.Id);
            Assert.AreEqual("隔离作业", sec03.Name);
            Assert.IsTrue(sec03.IsPlayable);
            Assert.AreEqual("Isometric25DPrototype", sec03.TargetSceneName);

            Assert.AreEqual("SEC-06", LoginSectorCatalog.Sectors[5].Id);
            Assert.AreEqual("最终审计", LoginSectorCatalog.Sectors[5].Name);
            Assert.IsFalse(LoginSectorCatalog.Sectors[5].IsPlayable);

            Assert.AreEqual(6, LoginSectorCatalog.ControlBindings.Length);
            Assert.AreEqual(3, LoginSectorCatalog.CoreRules.Length);
        }

        [Test]
        public void SettingsStore_SaveLoadReset_AndAudioVolumeApplyCorrectly()
        {
            float previousVolume = AudioListener.volume;
            try
            {
                LoginSettingsStore.DeleteKeys(TestPrefsPrefix);
                LoginSettingsData loadedDefault = LoginSettingsStore.Load(TestPrefsPrefix);
                Assert.AreEqual(80, loadedDefault.MasterVolume);
                Assert.AreEqual(65, loadedDefault.BgmVolume);
                Assert.AreEqual(85, loadedDefault.SfxVolume);
                Assert.AreEqual(LoginDisplayMode.BorderlessFullscreen, loadedDefault.DisplayMode);
                Assert.AreEqual(1, loadedDefault.ResolutionIndex);
                Assert.IsFalse(loadedDefault.HasSavedProgress);

                var custom = new LoginSettingsData
                {
                    MasterVolume = 42,
                    BgmVolume = 30,
                    SfxVolume = 95,
                    DisplayMode = LoginDisplayMode.Windowed,
                    ResolutionIndex = 2,
                    LastSectorId = "SEC-03"
                };

                LoginSettingsStore.Save(custom, TestPrefsPrefix);
                LoginSettingsData reloaded = LoginSettingsStore.Load(TestPrefsPrefix);
                Assert.AreEqual(custom, reloaded);
                Assert.IsTrue(reloaded.HasSavedProgress);

                LoginSettingsStore.ApplyAudio(reloaded);
                Assert.AreEqual(0.42f, AudioListener.volume, 0.001f);

                LoginSettingsData reset = LoginSettingsStore.ResetToDefaults(TestPrefsPrefix, preserveProgress: true);
                Assert.AreEqual(80, reset.MasterVolume);
                Assert.AreEqual(LoginDisplayMode.BorderlessFullscreen, reset.DisplayMode);
                Assert.AreEqual(1, reset.ResolutionIndex);
                Assert.AreEqual("SEC-03", reset.LastSectorId);
            }
            finally
            {
                AudioListener.volume = previousVolume;
            }
        }

        [Test]
        public void LoginScene_SaveAndReload_RetainsSkinHoverScriptsAndPostProcessing()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            string copyPath = "Assets/IsometricPrototype/Tests/EditMode/LoginSceneRoundTrip_" + Guid.NewGuid().ToString("N") + ".unity";
            try
            {
                Scene scene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
                Assert.IsTrue(EditorSceneManager.SaveScene(scene, copyPath, saveAsCopy: true));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Scene reloaded = EditorSceneManager.OpenScene(copyPath, OpenSceneMode.Single);

                LoginScreenController controller = UnityEngine.Object.FindFirstObjectByType<LoginScreenController>();
                Assert.IsNotNull(controller);
                var serializedController = new SerializedObject(controller);
                UnityEngine.Object skin = serializedController.FindProperty("uiSkin").objectReferenceValue;
                LoginPointerHoverNotifier[] hoverComponents = controller.GetComponentsInChildren<LoginPointerHoverNotifier>(true);
                Volume volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
                Assert.IsNotNull(volume);
                VolumeProfile profile = volume.sharedProfile;
                Assert.IsNotNull(profile);

                {
                    Assert.AreEqual("Assets/AccessMaze/Generated/UiV2/UiSkinV2.asset", AssetDatabase.GetAssetPath(skin), "皮肤必须在保存并重载后仍引用项目资产。");
                    Assert.AreEqual(5, hoverComponents.Length, "五个菜单的悬停组件必须在重载后仍能识别。");
                    for (int i = 0; i < hoverComponents.Length; i++)
                    {
                        MonoScript script = MonoScript.FromMonoBehaviour(hoverComponents[i]);
                        Assert.AreEqual("Assets/IsometricPrototype/Runtime/Login/LoginPointerHoverNotifier.cs", AssetDatabase.GetAssetPath(script), "悬停组件必须引用独立持久脚本。");
                    }

                    Assert.IsTrue(profile.TryGet(out ColorAdjustments colorAdjustments), "后处理配置必须保留色彩调整组件。");
                    Assert.IsTrue(profile.TryGet(out Vignette vignette), "后处理配置必须保留暗角组件。");
                    if (colorAdjustments != null)
                        Assert.AreEqual(AssetDatabase.GetAssetPath(profile), AssetDatabase.GetAssetPath(colorAdjustments), "色彩调整必须保存为配置子资产。");
                    if (vignette != null)
                        Assert.AreEqual(AssetDatabase.GetAssetPath(profile), AssetDatabase.GetAssetPath(vignette), "暗角必须保存为配置子资产。");
                    foreach (GameObject root in reloaded.GetRootGameObjects())
                    {
                        foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                            Assert.Zero(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject), node.name + " 不应包含丢失的脚本。");
                    }
                }
            }
            finally
            {
                if (previousSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(copyPath);
            }
        }

        [Test]
        public void LoginScene_BuildOrder_Typography_EventSystem_AndVisionConeStayInsideRoom()
        {
            Assert.IsTrue(System.IO.File.Exists(LoginScenePath), "LoginScene.unity 尚未生成，请先运行 Tools/Setup Login Scene。");

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            Assert.GreaterOrEqual(buildScenes.Length, 2, "Build Settings 至少应包含 LoginScene 与 Isometric25DPrototype。");
            Assert.AreEqual(LoginScenePath, buildScenes[0].path);
            Assert.IsTrue(buildScenes[0].enabled);
            Assert.AreEqual(PrototypeScenePath, buildScenes[1].path);
            Assert.IsTrue(buildScenes[1].enabled);

            Scene previousScene = EditorSceneManager.GetActiveScene();
            string previousScenePath = previousScene.path;

            Scene loginScene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
            try
            {
                // 1. Exactly one EventSystem with InputSystemUIInputModule
                EventSystem[] eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.AreEqual(1, eventSystems.Length, "LoginScene 应有且仅有一个 EventSystem。");
                Assert.IsNotNull(eventSystems[0].GetComponent<InputSystemUIInputModule>(), "EventSystem 必须挂载 InputSystemUIInputModule。");
                Assert.IsNull(eventSystems[0].GetComponent<StandaloneInputModule>(), "不应挂载旧版 StandaloneInputModule。");

                // 2. CanvasScaler 1600x900 + unified AaYuanWeiTuSi typography
                LoginScreenController controller = UnityEngine.Object.FindFirstObjectByType<LoginScreenController>();
                Assert.IsNotNull(controller, "LoginScene 缺少 LoginScreenController。");

                UnityEngine.UI.CanvasScaler scaler = controller.GetComponent<UnityEngine.UI.CanvasScaler>();
                Assert.IsNotNull(scaler);
                Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
                Assert.AreEqual(new Vector2(1600f, 900f), scaler.referenceResolution);

                Font expectedFont = ProjectTypography.LoadPrimaryFont();
                UnityEngine.UI.Text[] allTexts = controller.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                Assert.Greater(allTexts.Length, 25, "登录界面文字节点数量过少。");
                for (int i = 0; i < allTexts.Length; i++)
                {
                    Assert.AreSame(expectedFont, allTexts[i].font, $"文本节点 {allTexts[i].name} 未使用项目主字体 AaYuanWeiTuSi。");
                    Assert.AreEqual(FontStyle.Normal, allTexts[i].fontStyle, $"文本节点 {allTexts[i].name} 不应叠加粗体/斜体。");
                }

                // 3. VisionCone strict room floor containment & occlusion across full [-26°, +26°] sweep
                LoginBackdropDirector director = UnityEngine.Object.FindFirstObjectByType<LoginBackdropDirector>();
                Assert.IsNotNull(director, "LoginScene 缺少 LoginBackdropDirector。");
                Assert.IsNotNull(director.VisionCone, "LoginBackdropDirector 未绑定 ProjectedVisionCone。");

                Physics2D.SyncTransforms();
                int totalOccludedAcrossSweep = 0;
                const int angleSamples = 13;
                for (int step = 0; step < angleSamples; step++)
                {
                    float t = step / (float)(angleSamples - 1);
                    float angle = Mathf.Lerp(-director.SweepHalfAngleDegrees, director.SweepHalfAngleDegrees, t);
                    director.SetSweepAngleDegrees(angle, rebuildImmediately: true);

                    bool inside = director.AreAllVisionSamplesInsideRoom(0.035f, out Vector2 violatingPt, out int occludedCount);
                    Assert.IsTrue(
                        inside,
                        $"监控 C1 在扫视角 {angle:0.0}° 时存在视锥顶点越出机房地面边界：{violatingPt}");
                    totalOccludedAcrossSweep += occludedCount;
                }

                Assert.Greater(totalOccludedAcrossSweep, 0, "监控 C1 视锥应与机房墙体/内部矮墙立柱发生真实截断遮挡。");
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousScenePath) && !string.Equals(previousScenePath, LoginScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }
            }
        }

        [Test]
        public void LoginScene_SaveAndReload_RetainsUpdatedCameraRiserLensAndBeam()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            string copyPath = "Assets/IsometricPrototype/Tests/EditMode/LoginCameraRoundTrip_" + Guid.NewGuid().ToString("N") + ".unity";
            try
            {
                Scene scene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
                Assert.IsTrue(EditorSceneManager.SaveScene(scene, copyPath, saveAsCopy: true));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Scene reloaded = EditorSceneManager.OpenScene(copyPath, OpenSceneMode.Single);

                SpriteRenderer cameraSr = FindNamedComponentInScene<SpriteRenderer>(reloaded, "Camera_C1_ReadOnly");
                SpriteRenderer riserSr = FindNamedComponentInScene<SpriteRenderer>(reloaded, "Camera_C1_WallRiser");
                LoginBackdropDirector director = UnityEngine.Object.FindFirstObjectByType<LoginBackdropDirector>();
                Assert.IsNotNull(cameraSr, "LoginScene 缺少 Camera_C1_ReadOnly。");
                Assert.IsNotNull(riserSr, "LoginScene 缺少 Camera_C1_WallRiser。");
                Assert.IsNotNull(director, "LoginScene 缺少 LoginBackdropDirector。");

                ScriptableObject catalog = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/IsometricPrototype/IsometricArtCatalog.asset");
                Assert.IsNotNull(catalog, "缺少 IsometricArtCatalog 资产。");
                var serializedCatalog = new SerializedObject(catalog);
                Sprite expectedCameraSprite = serializedCatalog.FindProperty("Cameras").GetArrayElementAtIndex(6).objectReferenceValue as Sprite;
                Sprite expectedRiserSprite = serializedCatalog.FindProperty("ConduitExtras").GetArrayElementAtIndex(2).objectReferenceValue as Sprite;
                Assert.AreSame(expectedCameraSprite, cameraSr.sprite, "LoginScene 摄像头机身应为西南向只读 Cameras[6]。");
                Assert.AreSame(expectedRiserSprite, riserSr.sprite, "LoginScene 摄像头立管应为西南向在线 ConduitExtras[2]。");

                ProjectedVisionCone[] cones = cameraSr.GetComponentsInChildren<ProjectedVisionCone>(true);
                VisionBeamView[] beams = cameraSr.GetComponentsInChildren<VisionBeamView>(true);
                Transform beamOrigin = cameraSr.transform.Find("BeamOrigin");
                Assert.AreEqual(1, cones.Length, "Camera_C1_ReadOnly 下应有且仅有一个 ProjectedVisionCone。");
                Assert.AreEqual(1, beams.Length, "Camera_C1_ReadOnly 下应有且仅有一个 VisionBeamView。");
                Assert.IsNotNull(beamOrigin, "Camera_C1_ReadOnly 缺少 BeamOrigin 透镜锚点。");

                ProjectedVisionCone vision = cones[0];
                VisionBeamView beam = beams[0];
                Assert.IsNotNull(vision.Settings, "ProjectedVisionCone 缺少 VisionConeSettings。");
                Assert.IsTrue(vision.Settings.EnableBeam, "监控配置应启用透镜光束。");
                Assert.IsNull(vision.Target, "登录背景监控的 target 应保持为空。");
                Assert.AreSame(beamOrigin, vision.BeamOrigin, "保存重载后 ProjectedVisionCone.BeamOrigin 引用必须持久保留。");
                Assert.Less(Vector3.Distance(beamOrigin.localPosition, CameraLensAnchorUtility.DefaultSouthwestLocalOffset), 0.001f,
                    "西南向默认透镜锚点局部坐标应精准对齐左侧蓝色透镜中心 (-0.128906, 0.263106, 0)。");
                Assert.AreSame(vision, director.VisionCone, "LoginBackdropDirector 必须绑定到同一 ProjectedVisionCone。");

                Vector2 expectedFacing = new Vector2(-0.55f, -0.835f).normalized;
                Assert.Less(Vector2.Distance(director.BaseGroundFacing.normalized, expectedFacing), 0.001f, "登录扫视基准朝向应为归一化 (-0.55, -0.835)。");
                Assert.AreEqual(26f, director.SweepHalfAngleDegrees, 0.001f, "登录扫视半角应保持 26 度。");

                Vector2 expectedGroundOrigin = (Vector2)cameraSr.transform.position + vision.Settings.OriginOffset;
                Assert.Less(Vector2.Distance(vision.WorldOrigin, expectedGroundOrigin), 0.0001f, "地面检测原点必须保持在摄像头地面 pivot。");
                Assert.Greater(Vector2.Distance(beamOrigin.position, vision.WorldOrigin), 0.1f, "透镜锚点应与地面检测原点分离。");

                Physics2D.SyncTransforms();
                vision.Rebuild();

                MeshRenderer groundFillRenderer = vision.GetComponent<MeshRenderer>();
                LineRenderer outline = vision.GetComponent<LineRenderer>();
                MeshRenderer beamRenderer = beam.GetComponent<MeshRenderer>();
                Mesh beamMesh = beam.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsFalse(groundFillRenderer.enabled, "启用透镜光束时应隐藏立管脚底的地面填充尖角。");
                Assert.IsTrue(beamRenderer.enabled, "重载后透镜光束渲染器必须处于启用状态。");
                Assert.IsNotNull(beamMesh, "重载后透镜光束网格不能为空。");
                Assert.Greater(beamMesh.vertexCount, 2, "透镜光束应包含透镜起点与地面采样顶点。");
                Vector3 apexWorld = beam.transform.TransformPoint(beamMesh.vertices[0]);
                Assert.Less(Vector3.Distance(apexWorld, beamOrigin.position), 0.0001f, "光束网格首顶点世界位置必须等于蓝色透镜位置。");

                Assert.IsTrue(outline.enabled, "轮廓线应处于启用状态。");
                Vector3 outlineStart = outline.useWorldSpace
                    ? outline.GetPosition(0)
                    : outline.transform.TransformPoint(outline.GetPosition(0));
                Vector3 outlineEnd = outline.useWorldSpace
                    ? outline.GetPosition(outline.positionCount - 1)
                    : outline.transform.TransformPoint(outline.GetPosition(outline.positionCount - 1));
                Assert.Less(Vector2.Distance(outlineStart, beamOrigin.position), 0.0001f, "轮廓线起点必须位于蓝色透镜中心。");
                Assert.Less(Vector2.Distance(outlineEnd, beamOrigin.position), 0.0001f, "轮廓线终点必须回到蓝色透镜中心。");
            }
            finally
            {
                if (previousSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(copyPath);
            }
        }

        [Test]
        public void LoginScene_RefreshMenu_IsIdempotent_PreservesLensTweak_AndGuardsContext()
        {
            System.Type setupType = System.Type.GetType("IsometricPrototype.Editor.LoginSceneSetup, Assembly-CSharp-Editor");
            Assert.IsNotNull(setupType, "缺少 IsometricPrototype.Editor.LoginSceneSetup 类型。");

            System.Reflection.MethodInfo refreshMenu = setupType.GetMethod("RefreshLoginSceneCamera", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            System.Reflection.MethodInfo validateMenu = setupType.GetMethod("ValidateRefreshLoginSceneCamera", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            System.Reflection.MethodInfo refreshInScene = setupType.GetMethod("RefreshLoginCameraInScene", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            Assert.IsNotNull(refreshMenu, "LoginSceneSetup 缺少 Tools/Refresh Login Scene Camera 入口方法 RefreshLoginSceneCamera。");
            Assert.IsNotNull(validateMenu, "LoginSceneSetup 缺少菜单可用性校验方法 ValidateRefreshLoginSceneCamera。");
            Assert.IsNotNull(refreshInScene, "LoginSceneSetup 缺少局部刷新辅助方法 RefreshLoginCameraInScene。");

            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            EditorBuildSettingsScene[] previousBuildScenes = EditorBuildSettings.scenes;
            string copyPath = "Assets/IsometricPrototype/Tests/EditMode/LoginCameraRefresh_" + Guid.NewGuid().ToString("N") + ".unity";
            try
            {
                // 1. 非 LoginScene 活动场景时菜单不可用且直接调用会报错并不修改场景。
                Scene emptyScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Assert.IsFalse((bool)validateMenu.Invoke(null, null), "非 LoginScene 活动场景时刷新菜单必须禁用。");
                var nonLoginEx = Assert.Throws<System.Reflection.TargetInvocationException>(() => refreshMenu.Invoke(null, null));
                Assert.IsInstanceOf<InvalidOperationException>(nonLoginEx.InnerException, "非 LoginScene 时调用刷新必须明确抛出异常。");
                Assert.AreEqual(0, emptyScene.rootCount, "被拒绝的刷新调用不得改动当前空场景。");

                // 2. 缺失必要节点时清晰报错，且不生成 BeamOrigin/VisionBeam 半成品。
                Scene loginScene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
                Assert.IsTrue((bool)validateMenu.Invoke(null, null), "LoginScene 为活动场景且非运行状态时刷新菜单应可用。");
                Assert.IsTrue(EditorSceneManager.SaveScene(loginScene, copyPath, saveAsCopy: true));

                Scene missingNodeScene = EditorSceneManager.OpenScene(copyPath, OpenSceneMode.Single);
                SpriteRenderer missingCameraSr = FindNamedComponentInScene<SpriteRenderer>(missingNodeScene, "Camera_C1_ReadOnly");
                SpriteRenderer missingRiserSr = FindNamedComponentInScene<SpriteRenderer>(missingNodeScene, "Camera_C1_WallRiser");
                Assert.IsNotNull(missingCameraSr);
                Assert.IsNotNull(missingRiserSr);
                Transform existingOrigin = missingCameraSr.transform.Find("BeamOrigin");
                if (existingOrigin != null) UnityEngine.Object.DestroyImmediate(existingOrigin.gameObject);
                Transform existingBeam = missingCameraSr.transform.Find("VisionBeam");
                if (existingBeam != null) UnityEngine.Object.DestroyImmediate(existingBeam.gameObject);
                UnityEngine.Object.DestroyImmediate(missingRiserSr.gameObject);

                var missingEx = Assert.Throws<System.Reflection.TargetInvocationException>(() =>
                    refreshInScene.Invoke(null, new object[] { missingNodeScene, false }));
                Assert.IsInstanceOf<InvalidOperationException>(missingEx.InnerException, "缺失必要节点时必须清晰报告错误。");
                Assert.IsNull(missingCameraSr.transform.Find("BeamOrigin"), "节点缺失失败后不得生成 BeamOrigin 半成品。");
                Assert.IsNull(missingCameraSr.transform.Find("VisionBeam"), "节点缺失失败后不得生成 VisionBeam 半成品。");

                // 3. 在完整副本上重复刷新两次：幂等无重复、保留手工锚点微调、地面原点不变且不改 Build Settings。
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Scene validCopy = EditorSceneManager.OpenScene(copyPath, OpenSceneMode.Single);
                SpriteRenderer cameraSr = FindNamedComponentInScene<SpriteRenderer>(validCopy, "Camera_C1_ReadOnly");
                Assert.IsNotNull(cameraSr);
                refreshInScene.Invoke(null, new object[] { validCopy, false });

                ProjectedVisionCone vision = cameraSr.GetComponentInChildren<ProjectedVisionCone>(true);
                Transform anchor = cameraSr.transform.Find("BeamOrigin");
                Assert.IsNotNull(vision);
                Assert.IsNotNull(anchor);
                Vector2 groundOrigin = vision.WorldOrigin;
                Vector3 tweakedLocalPos = new Vector3(0.18f, 0.31f, 0f);
                anchor.localPosition = tweakedLocalPos;

                refreshInScene.Invoke(null, new object[] { validCopy, false });

                Assert.AreEqual(1, cameraSr.GetComponentsInChildren<ProjectedVisionCone>(true).Length, "重复刷新不得产生重复 VisionCone。");
                Assert.AreEqual(1, cameraSr.GetComponentsInChildren<VisionBeamView>(true).Length, "重复刷新不得产生重复 VisionBeam。");
                Assert.AreSame(anchor, cameraSr.transform.Find("BeamOrigin"), "重复刷新应复用现有 BeamOrigin。");
                Assert.Less(Vector3.Distance(anchor.localPosition, tweakedLocalPos), 0.0001f, "重复刷新不得覆盖手工微调的透镜锚点位置。");
                Assert.Less(Vector2.Distance(vision.WorldOrigin, groundOrigin), 0.0001f, "重复刷新不得改变地面检测原点。");

                EditorBuildSettingsScene[] afterBuildScenes = EditorBuildSettings.scenes;
                Assert.AreEqual(previousBuildScenes.Length, afterBuildScenes.Length, "局部刷新不得修改 Build Settings 数量。");
                for (int i = 0; i < previousBuildScenes.Length; i++)
                {
                    Assert.AreEqual(previousBuildScenes[i].path, afterBuildScenes[i].path, "局部刷新不得修改 Build Settings 场景顺序。");
                    Assert.AreEqual(previousBuildScenes[i].enabled, afterBuildScenes[i].enabled, "局部刷新不得修改 Build Settings 启用状态。");
                }
            }
            finally
            {
                if (previousSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(copyPath);
            }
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
    }
}
